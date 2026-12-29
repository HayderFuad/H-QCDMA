using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;

namespace HQcdma.UI;

public sealed record ConsoleLogLine(string Text, string ColorHex);

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public event EventHandler? CanExecuteChanged;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter)
    {
        if (CanExecute(parameter))
            _execute(parameter);
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class MainWindowViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly AppEngine _engine;
    private readonly IAppLogger _logger;
    private readonly ConfigurationManager _config;
    private readonly OperationHistoryStore _history;
    private readonly DeviceManagerService _deviceManager;
    private readonly DispatcherTimer? _clockTimer;
    private readonly SemaphoreSlim _opGate = new(1, 1);
    private CancellationTokenSource? _activeOpCts;
    private bool _disposed;

    private readonly EventHandler<LogEntry> _logEntryHandler;
    private readonly EventHandler _historyChangedHandler;
    private readonly EventHandler _profilesChangedHandler;

    private string _activePage = "CDMA";
    private string _statusMessage = "Ready.";
    private string _currentClock = DateTime.Now.ToString("d/M/yyyy HH:mm");
    private bool _isBusy;

    private bool _queryAtiOnProbe;

    // Functional tabs
    private string _apkPath = string.Empty;
    private string _apkResult = "Select a .apk file and connect an authorized ADB device.";
    private bool _rebootConfirmed;
    private string _maintenanceDir;
    private bool _maintenanceConfirmedCleanup;
    private string _maintenanceResult = "Dry-run mode is default. Nothing is deleted without confirmation.";
    private string _archivePath = string.Empty;
    private string _archiveResult = "Enter a ZIP archive path to inspect safely (Zip-Slip & size guarded).";

    // Settings
    private string _customAdbPath;
    private bool _explicitTestMode;
    private bool _isDarkTheme;
    private int _commandTimeoutSeconds;
    private int _apkTimeoutSeconds;
    private int _serialBaudRate;
    private string _settingsStatus = string.Empty;
    private DeviceInfo? _selectedDevice;

    // Project file management (.hqproj)
    private HqProjectDocument? _currentProject;
    private string? _currentProjectPath;
    private string _currentProjectName = "Untitled";
    private string _projectNotes = string.Empty;
    private bool _isProjectDirty;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Optional async UI confirmation delegate called before discarding unsaved project changes.
    /// Returns true to discard and continue, false to abort.
    /// </summary>
    public Func<Task<bool>>? ConfirmDiscardUnsavedAsync { get; set; }

    public string ProductName => AppMetadata.ProductName;
    public string ProductVersion => AppMetadata.Version;
    public string DeveloperName => AppMetadata.DeveloperName;
    public string ProductCopyright => AppMetadata.Copyright;
    public string ProductDescription => AppMetadata.Description;
    public string WindowTitle => _currentProject is null
        ? $"{AppMetadata.ProductName} v{AppMetadata.Version}"
        : $"{AppMetadata.ProductName} v{AppMetadata.Version} — {_currentProjectName}{(_isProjectDirty ? "*" : string.Empty)}";
    public string DataDirectory => _engine.DataDirectory;
    public string AdbStatus => _deviceManager.ResolvedAdbPath ?? "Not detected (install Android Platform Tools or configure in Settings)";
    public string RuntimeSummary => $"{System.Runtime.InteropServices.RuntimeInformation.OSDescription} • .NET {Environment.Version}";

    public HqProjectDocument? CurrentProject => _currentProject;
    public string? CurrentProjectPath
    {
        get => _currentProjectPath;
        private set { if (Set(ref _currentProjectPath, value)) Raise(nameof(WindowTitle)); }
    }
    public string CurrentProjectName
    {
        get => _currentProjectName;
        set
        {
            if (Set(ref _currentProjectName, value))
            {
                MarkProjectDirty();
                Raise(nameof(WindowTitle));
            }
        }
    }
    public string ProjectNotes
    {
        get => _projectNotes;
        set { if (Set(ref _projectNotes, value)) MarkProjectDirty(); }
    }
    public bool IsProjectDirty
    {
        get => _isProjectDirty;
        private set { if (Set(ref _isProjectDirty, value)) Raise(nameof(WindowTitle)); }
    }

    public ObservableCollection<DeviceInfo> Devices { get; } = new();
    public ObservableCollection<LogEntry> Logs { get; } = new();
    public ObservableCollection<ConsoleLogLine> ConsoleLines { get; } = new();
    public ObservableCollection<OperationRecord> History { get; } = new();
    public ObservableCollection<DeviceProfile> DeviceProfiles { get; } = new();
    public ObservableCollection<ArchiveEntryInfo> ArchiveEntries { get; } = new();
    public ObservableCollection<string> RecentProjects { get; } = new();

    public IReadOnlyList<int> BaudRates { get; } = new[] { 9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600 };

    public string ActivePage
    {
        get => _activePage;
        set { if (Set(ref _activePage, value)) RaisePageVisibility(); }
    }

    // Exact original 7 tabs
    public bool IsCdmaPage => ActivePage.Equals("CDMA", StringComparison.OrdinalIgnoreCase);
    public bool IsNet3g4gPage => ActivePage.Equals("3G4G", StringComparison.OrdinalIgnoreCase);
    public bool IsSamsungPage => ActivePage.Equals("SAMSUNG", StringComparison.OrdinalIgnoreCase);
    public bool IsLgPage => ActivePage.Equals("LG", StringComparison.OrdinalIgnoreCase);
    public bool IsAdbPage => ActivePage.Equals("ADB", StringComparison.OrdinalIgnoreCase);
    public bool IsSettingsPage => ActivePage.Equals("Settings", StringComparison.OrdinalIgnoreCase);
    public bool IsInfoPage => ActivePage.Equals("Info", StringComparison.OrdinalIgnoreCase);

    public string StatusMessage { get => _statusMessage; set => Set(ref _statusMessage, value); }
    public string CurrentClock { get => _currentClock; set => Set(ref _currentClock, value); }
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
            {
                Raise(nameof(IsNotBusy));
                PostToUi(RaiseOperationCanExecuteChanged);
            }
        }
    }
    public bool IsNotBusy => !_isBusy;

    public bool QueryAtiOnProbe { get => _queryAtiOnProbe; set => Set(ref _queryAtiOnProbe, value); }

    public string ApkPath { get => _apkPath; set => Set(ref _apkPath, value); }
    public string ApkResult { get => _apkResult; set => Set(ref _apkResult, value); }
    public bool RebootConfirmed { get => _rebootConfirmed; set => Set(ref _rebootConfirmed, value); }
    public string MaintenanceDir { get => _maintenanceDir; set => Set(ref _maintenanceDir, value); }
    public bool MaintenanceConfirmedCleanup { get => _maintenanceConfirmedCleanup; set => Set(ref _maintenanceConfirmedCleanup, value); }
    public string MaintenanceResult { get => _maintenanceResult; set => Set(ref _maintenanceResult, value); }
    public string ArchivePath { get => _archivePath; set => Set(ref _archivePath, value); }
    public string ArchiveResult { get => _archiveResult; set => Set(ref _archiveResult, value); }

    public string CustomAdbPath { get => _customAdbPath; set => Set(ref _customAdbPath, value); }
    public bool ExplicitTestMode { get => _explicitTestMode; set => Set(ref _explicitTestMode, value); }
    public bool IsDarkTheme { get => _isDarkTheme; set { if (Set(ref _isDarkTheme, value)) ApplyTheme(); } }
    public int CommandTimeoutSeconds { get => _commandTimeoutSeconds; set => Set(ref _commandTimeoutSeconds, value); }
    public int ApkTimeoutSeconds { get => _apkTimeoutSeconds; set => Set(ref _apkTimeoutSeconds, value); }
    public int SerialBaudRate { get => _serialBaudRate; set => Set(ref _serialBaudRate, value); }
    public string SettingsStatus { get => _settingsStatus; set => Set(ref _settingsStatus, value); }

    public DeviceInfo? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (Set(ref _selectedDevice, value))
            {
                _deviceManager.SelectDevice(value);
                Raise(nameof(ConnectionSummary));
                Raise(nameof(SelectedModelText));
                Raise(nameof(SelectedIdText));
            }
        }
    }

    public bool IsTestModeBannerVisible => _config.Current.ExplicitTestModeEnabled;
    public string ConnectionSummary => SelectedDevice is null
        ? "No device / COM port selected"
        : $"{SelectedDevice.DisplayName} ({SelectedDevice.State})";
    public string SelectedModelText => SelectedDevice?.Model ?? SelectedDevice?.VidPid ?? "N/A";
    public string SelectedIdText => SelectedDevice?.Id ?? "N/A";
    public string SystemStatusText => IsTestModeBannerVisible
        ? "[TEST MODE] Simulated"
        : "Live Mode (asInvoker)";

    public string HostNetworkSummary
    {
        get
        {
            try
            {
                var nics = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
                    .Select(n => $"{n.Name} ({n.NetworkInterfaceType})")
                    .ToArray();
                return nics.Length == 0 ? "No active network adapters reported." : string.Join("\n", nics);
            }
            catch (Exception ex)
            {
                return $"Unable to query network interfaces: {ex.Message}";
            }
        }
    }

    public ICommand NavigateCommand { get; }
    public ICommand ScanDevicesCommand { get; }
    public ICommand RefreshInfoCommand { get; }
    public ICommand ProbeSerialCommand { get; }
    public ICommand RebootDeviceCommand { get; }
    public ICommand InstallApkCommand { get; }
    public ICommand RunMaintenanceCommand { get; }
    public ICommand InspectArchiveCommand { get; }
    public ICommand SaveSettingsCommand { get; }
    public ICommand BackupConfigCommand { get; }
    public ICommand RestoreConfigCommand { get; }
    public ICommand ClearLogsCommand { get; }
    public ICommand RestrictedActionCommand { get; }
    public ICommand StartActiveTabCommand { get; }
    public ICommand CancelOperationCommand { get; }

    public MainWindowViewModel(
        AppEngine engine,
        IAppLogger logger,
        ConfigurationManager config,
        OperationHistoryStore history,
        DeviceManagerService deviceManager)
    {
        _engine = engine;
        _logger = logger;
        _config = config;
        _history = history;
        _deviceManager = deviceManager;

        _maintenanceDir = config.Current.DownloadsDirectory;
        _customAdbPath = config.Current.CustomAdbPath;
        _explicitTestMode = config.Current.ExplicitTestModeEnabled;
        _isDarkTheme = config.Current.Theme == AppThemeMode.Dark;
        _commandTimeoutSeconds = config.Current.CommandTimeoutSeconds;
        _apkTimeoutSeconds = config.Current.ApkInstallTimeoutSeconds;
        _serialBaudRate = config.Current.SerialBaudRate;

        NavigateCommand = new RelayCommand(p => { if (p is string page) ApplyInitialTab(page); });
        ScanDevicesCommand = new RelayCommand(_ => DispatchGuarded(() => ScanDevicesAsync()), _ => !IsBusy);
        RefreshInfoCommand = new RelayCommand(_ => DispatchGuarded(() => RefreshInfoAsync()), _ => !IsBusy);
        ProbeSerialCommand = new RelayCommand(_ => DispatchGuarded(() => ProbeSerialAsync()), _ => !IsBusy);
        RebootDeviceCommand = new RelayCommand(_ => DispatchGuarded(() => RebootDeviceAsync()), _ => !IsBusy);
        InstallApkCommand = new RelayCommand(_ => DispatchGuarded(() => InstallApkAsync()), _ => !IsBusy);
        RunMaintenanceCommand = new RelayCommand(_ => DispatchGuarded(() => RunMaintenanceAsync()), _ => !IsBusy);
        InspectArchiveCommand = new RelayCommand(_ => DispatchGuarded(() => InspectArchiveAsync()), _ => !IsBusy);
        SaveSettingsCommand = new RelayCommand(_ => SaveSettings());
        BackupConfigCommand = new RelayCommand(_ => BackupConfig());
        RestoreConfigCommand = new RelayCommand(_ => RestoreConfig());
        ClearLogsCommand = new RelayCommand(_ => ClearConsole());
        RestrictedActionCommand = new RelayCommand(p => ExplainRestrictedOperation(p?.ToString() ?? "Operation"));
        StartActiveTabCommand = new RelayCommand(_ => DispatchGuarded(() => RunPrimaryStartActionAsync()), _ => !IsBusy);
        CancelOperationCommand = new RelayCommand(_ => CancelActiveOperation(), _ => IsBusy);

        WriteStartupBanner();
        RefreshHistory();
        RefreshProfiles();
        RefreshRecentProjects();

        _logEntryHandler = (_, e) => PostToUi(() =>
        {
            Logs.Insert(0, e);
            while (Logs.Count > 500) Logs.RemoveAt(Logs.Count - 1);
            AppendConsole($"[{e.TimestampUtc.ToLocalTime():HH:mm:ss}] {e.Category}: {e.Message}", ColorForLogLevel(e.Level));
        });
        _historyChangedHandler = (_, _) => PostToUi(RefreshHistory);
        _profilesChangedHandler = (_, _) => PostToUi(RefreshProfiles);

        _logger.EntryWritten += _logEntryHandler;
        _deviceManager.HistoryChanged += _historyChangedHandler;
        _deviceManager.ProfilesChanged += _profilesChangedHandler;

        if (Application.Current is not null)
        {
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _clockTimer.Tick += (_, _) => CurrentClock = DateTime.Now.ToString("d/M/yyyy HH:mm");
            _clockTimer.Start();
        }
    }

    public bool ApplyInitialTab(string? tab)
    {
        var normalized = ProjectFileFormat.NormalizeTab(tab);
        if (normalized is null)
        {
            _logger.Warn("UI", $"Ignoring invalid tab identifier '{tab}'; keeping '{ActivePage}'.");
            return false;
        }
        ActivePage = normalized;
        return true;
    }

    public void StopTimers() => _clockTimer?.Stop();

    public void CancelActiveOperation()
    {
        var cts = _activeOpCts;
        if (cts is not null && !cts.IsCancellationRequested)
        {
            StatusMessage = "Canceling current operation...";
            AppendConsole(">> Cancel requested...", "#FBBF24");
            cts.Cancel();
        }
    }

    public void ReportUnexpectedError(string source, Exception ex)
    {
        var err = _engine.Errors.Handle("UI_UNHANDLED", $"Unexpected error in {source}: {ex.Message}", ex);
        _logger.Error("UI", err.Message, ex.GetType().Name);
        StatusMessage = err.Message;
        AppendConsole($"> ERROR [{err.Code}]: {err.Message}", "#F87171");
    }

    private void DispatchGuarded(Func<Task> taskFactory)
    {
        _ = RunTaskWithTrapAsync(taskFactory);
    }

    private async Task RunTaskWithTrapAsync(Func<Task> taskFactory)
    {
        try
        {
            await taskFactory();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operation canceled.";
            AppendConsole("> Operation canceled.", "#FBBF24");
        }
        catch (Exception ex)
        {
            ReportUnexpectedError("Operation", ex);
        }
    }

    private async Task<bool> RunGuardedAsync(string operationName, Func<CancellationToken, Task> action)
    {
        if (!await _opGate.WaitAsync(0))
        {
            StatusMessage = $"Another operation is currently running; cannot start '{operationName}'.";
            AppendConsole($"> [BUSY] Ignored concurrent '{operationName}' request.", "#FBBF24");
            _logger.Warn("UI", $"Blocked concurrent operation: {operationName}");
            return false;
        }

        using var cts = new CancellationTokenSource();
        _activeOpCts = cts;
        IsBusy = true;
        try
        {
            await action(cts.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"{operationName} canceled.";
            AppendConsole($"> {operationName} canceled.", "#FBBF24");
            _logger.Warn("UI", $"{operationName} was canceled by user.");
            return false;
        }
        catch (Exception ex)
        {
            ReportUnexpectedError(operationName, ex);
            return false;
        }
        finally
        {
            _activeOpCts = null;
            IsBusy = false;
            _opGate.Release();
        }
    }

    private void WriteStartupBanner()
    {
        ConsoleLines.Add(new ConsoleLogLine($"> ═════════════ ( {AppMetadata.ProductName} v{AppMetadata.Version} ) ═════════════", "#4BE07C"));
        ConsoleLines.Add(new ConsoleLogLine($"> Developer : {AppMetadata.DeveloperName}", "#E6E244"));
        ConsoleLines.Add(new ConsoleLogLine($"> Mode      : {SystemStatusText}", "#56D4E8"));
        ConsoleLines.Add(new ConsoleLogLine($"> ADB       : {AdbStatus}", "#D6DCE0"));
        ConsoleLines.Add(new ConsoleLogLine($"> Policy    : Documented & authorized operations only.", "#E098A4"));
        ConsoleLines.Add(new ConsoleLogLine("> Click the port refresh button (≡) or START to scan real devices.", "#9CA3AF"));
    }

    public Task RunPrimaryStartActionAsync()
        => RunGuardedAsync("Start", async ct =>
        {
            if (IsCdmaPage || IsNet3g4gPage)
            {
                if (SelectedDevice is { Transport: DeviceTransportKind.SerialPort })
                {
                    await ProbeSerialCoreAsync(ct);
                }
                else
                {
                    AppendConsole(">> Starting Device & Serial Port Scan...", "#E098A4");
                    await ScanDevicesCoreAsync(ct);
                    if (SelectedDevice is { Transport: DeviceTransportKind.SerialPort })
                        await ProbeSerialCoreAsync(ct);
                    else
                        AppendConsole("> Note: Carrier unlock / NV / SPC / Policyman commands are restricted and unavailable in H-QCDMA.", "#FBBF24");
                }
                return;
            }

            if (IsAdbPage || IsSamsungPage || IsLgPage)
            {
                await ScanDevicesCoreAsync(ct);
                if (SelectedDevice is { Transport: DeviceTransportKind.Adb, State: DeviceConnectionState.Connected }
                    or { IsSimulatedTestDevice: true })
                {
                    await RefreshInfoCoreAsync(ct);
                }
            }
        });

    private void ExplainRestrictedOperation(string label)
    {
        var msg = $"[UNAVAILABLE] '{label}' requires undocumented/proprietary OEM protocol or is excluded by security policy. H-QCDMA does not simulate fake success.";
        AppendConsole($"> {msg}", "#FBBF24");
        StatusMessage = $"Unavailable: {label} (restricted / undocumented protocol)";
        _logger.Warn("Policy", msg);
    }

    public Task ScanDevicesAsync() => RunGuardedAsync("ScanDevices", ScanDevicesCoreAsync);

    private async Task ScanDevicesCoreAsync(CancellationToken ct)
    {
        StatusMessage = "Scanning ADB, Serial/COM, and USB/WPD devices...";
        AppendConsole(">> Scanning ADB devices, Serial/COM ports, and USB/WPD hardware...", "#E098A4");
        var res = await _deviceManager.ScanDevicesAsync(ct);
        if (!res.IsSuccess)
        {
            AppendConsole($"> ERROR [{res.Error!.Code}]: {res.Error.Message}", "#F87171");
            StatusMessage = res.Error.Message;
            return;
        }

        PostToUi(() =>
        {
            Devices.Clear();
            if (res.Value is not null)
            {
                foreach (var d in res.Value) Devices.Add(d);
            }
            SelectedDevice = _deviceManager.SelectedDevice;
            Raise(nameof(AdbStatus));
            StatusMessage = $"Scan complete: {Devices.Count} item(s) detected.";
            AppendConsole($"> Detected {Devices.Count} device/port item(s).", Devices.Count > 0 ? "#4BE07C" : "#9CA3AF");
            foreach (var lost in _deviceManager.LastDisconnectedIds)
                AppendConsole($"  ! DISCONNECTED: {lost}", "#FBBF24");
            foreach (var d in Devices)
            {
                var extra = !string.IsNullOrWhiteSpace(d.VidPid) ? $" VID:PID={d.VidPid}" : string.Empty;
                var cls = !string.IsNullOrWhiteSpace(d.PnpClass) ? $"/{d.PnpClass}" : string.Empty;
                AppendConsole($"  • {d.DisplayName} [{d.Transport}{cls}] — {d.State} ({d.Id}){extra}", d.IsSimulatedTestDevice ? "#FBBF24" : "#56D4E8");
            }
            foreach (var hint in _deviceManager.LastScanHints)
                AppendConsole($"> {hint}", "#FBBF24");
        });
    }

    public Task RefreshInfoAsync() => RunGuardedAsync("ReadDeviceInfo", RefreshInfoCoreAsync);

    private async Task RefreshInfoCoreAsync(CancellationToken ct)
    {
        if (SelectedDevice is not null)
            AppendConsole($"> PORT : {SelectedDevice.DisplayName} ({SelectedDevice.Id})", "#E6E244");
        AppendConsole(">> Reading authorized device properties...", "#E098A4");
        var res = await _deviceManager.RefreshSelectedDeviceInfoAsync(ct);
        if (res.IsSuccess && res.Value is not null)
        {
            var d = res.Value;
            AppendConsole($"> Manufacturer   : {d.Manufacturer ?? "N/A"}", "#4BE07C");
            AppendConsole($"> Model          : {d.Model ?? d.DisplayName}", "#4BE07C");
            AppendConsole($"> Android Ver    : {d.AndroidVersion ?? "N/A"}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(d.SdkLevel))
                AppendConsole($"> SDK Level      : {d.SdkLevel}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(d.SecurityPatch))
                AppendConsole($"> Security Patch : {d.SecurityPatch}", "#56D4E8");
            AppendConsole($"> Build ID       : {d.BuildId ?? "N/A"}", "#56D4E8");
            AppendConsole($"> Product        : {d.Product ?? "N/A"}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(d.Hardware))
                AppendConsole($"> Hardware       : {d.Hardware}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(d.Platform))
                AppendConsole($"> Platform       : {d.Platform}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(d.CpuAbi))
                AppendConsole($"> CPU ABI        : {d.CpuAbi}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(d.VidPid))
                AppendConsole($"> USB VID:PID    : {d.VidPid}", "#56D4E8");
            StatusMessage = $"Updated info for {d.DisplayName}";
        }
        else
        {
            AppendConsole($"> ERROR [{res.Error!.Code}]: {res.Error.Message}", "#F87171");
            StatusMessage = res.Error.Message;
        }
        PostToUi(() => SelectedDevice = _deviceManager.SelectedDevice);
    }

    public Task ProbeSerialAsync() => RunGuardedAsync("SerialProbe", ProbeSerialCoreAsync);

    private async Task ProbeSerialCoreAsync(CancellationToken ct)
    {
        AppendConsole($"> PORT : {SelectedDevice?.Id ?? "(none)"} @ {SerialBaudRate} baud", "#E6E244");
        AppendConsole(">> Opening serial port (read-only diagnostic probe)...", "#E098A4");
        var res = await _deviceManager.ProbeSelectedSerialPortAsync(QueryAtiOnProbe, ct);
        if (res.IsSuccess && res.Value is not null)
        {
            var r = res.Value;
            AppendConsole($"> {r.Message}", r.OpenedSuccessfully ? "#4BE07C" : "#FBBF24");
            if (r.OpenedSuccessfully)
                AppendConsole($"> Signals        : CTS={r.CtsHolding}  DSR={r.DsrHolding}  CD={r.CdHolding}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(r.AtiResponse))
                AppendConsole($"> ATI Response   : {r.AtiResponse}", "#4BE07C");
            if (!string.IsNullOrWhiteSpace(r.ModemManufacturer))
                AppendConsole($"> Modem Mfg      : {r.ModemManufacturer}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(r.ModemModel))
                AppendConsole($"> Modem Model    : {r.ModemModel}", "#56D4E8");
            if (!string.IsNullOrWhiteSpace(r.ModemFirmware))
                AppendConsole($"> Modem Firmware : {r.ModemFirmware}", "#56D4E8");
            StatusMessage = r.Message;
        }
        else
        {
            AppendConsole($"> ERROR [{res.Error!.Code}]: {res.Error.Message}", "#F87171");
            StatusMessage = res.Error.Message;
        }
    }

    public Task RebootDeviceAsync() => RunGuardedAsync("RebootDevice", async ct =>
    {
        var res = await _deviceManager.RebootSelectedDeviceAsync(RebootConfirmed, ct);
        if (res.IsSuccess)
        {
            AppendConsole($"> {res.Value}", "#4BE07C");
            StatusMessage = res.Value!;
        }
        else
        {
            AppendConsole($"> ERROR [{res.Error!.Code}]: {res.Error.Message}", "#F87171");
            StatusMessage = res.Error.Message;
        }
    });

    public Task InstallApkAsync() => RunGuardedAsync("InstallApk", async ct =>
    {
        ApkResult = "Validating APK and target device...";
        AppendConsole(">> Starting APK Installation...", "#E098A4");
        var res = await _deviceManager.InstallApkAsync(ApkPath, ct);
        ApkResult = res.IsSuccess ? res.Value! : $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
        AppendConsole($"> {ApkResult}", res.IsSuccess ? "#4BE07C" : "#F87171");
        StatusMessage = ApkResult;
    });

    public Task RunMaintenanceAsync() => RunGuardedAsync("Maintenance", async ct =>
    {
        AppendConsole(">> Running Downloads Maintenance (SHA-256 hash & cleanup check)...", "#E098A4");
        var res = await _deviceManager.RunMaintenanceAsync(MaintenanceDir, MaintenanceConfirmedCleanup, ct);
        if (res.IsSuccess && res.Value is not null)
        {
            var s = res.Value;
            MaintenanceResult = $"checked={s.Checked}, hashed={s.Hashed}, verified={s.Verified}, removed={s.Removed}, skippedActive={s.SkippedActive}, errors={s.SkippedErrors}, reclaimed={s.BytesReclaimed} bytes (cleanup={MaintenanceConfirmedCleanup})";
            AppendConsole($"> Maintenance finished...OK ({MaintenanceResult})", "#4BE07C");
        }
        else
        {
            MaintenanceResult = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
            AppendConsole($"> {MaintenanceResult}", "#F87171");
        }
        StatusMessage = MaintenanceResult;
    });

    public void InspectArchive() => InspectArchiveAsync().GetAwaiter().GetResult();

    public Task InspectArchiveAsync() => RunGuardedAsync("InspectArchive", async ct =>
    {
        var path = ArchivePath;
        var res = await Task.Run(() => ArchiveInspector.ListZipEntries(path), ct).ConfigureAwait(false);
        PostToUi(() =>
        {
            ArchiveEntries.Clear();
            if (res.IsSuccess && res.Value is not null)
            {
                foreach (var item in res.Value) ArchiveEntries.Add(item);
                var unsafeCount = res.Value.Count(e => !e.IsPathSafe);
                ArchiveResult = $"Inspected {res.Value.Count} entries ({unsafeCount} unsafe path(s) flagged).";
                AppendConsole($"> Archive inspected...OK ({ArchiveResult})", unsafeCount == 0 ? "#4BE07C" : "#FBBF24");
            }
            else
            {
                ArchiveResult = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
                AppendConsole($"> {ArchiveResult}", "#F87171");
            }
            StatusMessage = ArchiveResult;
        });
    });

    public void SaveSettings()
    {
        var updated = new AppSettings
        {
            SchemaVersion = AppMetadata.ConfigSchemaVersion,
            Theme = IsDarkTheme ? AppThemeMode.Dark : AppThemeMode.Light,
            CustomAdbPath = (CustomAdbPath ?? string.Empty).Trim(),
            CommandTimeoutSeconds = CommandTimeoutSeconds,
            ApkInstallTimeoutSeconds = ApkTimeoutSeconds,
            SerialBaudRate = SerialBaudRate,
            DownloadsDirectory = (MaintenanceDir ?? string.Empty).Trim(),
            ExplicitTestModeEnabled = ExplicitTestMode,
            MaxHistoryEntries = _config.Current.MaxHistoryEntries,
            UiFontSize = _config.Current.UiFontSize,
            RecentProjects = _config.Current.RecentProjects.ToList()
        };

        var res = _config.Save(updated);
        if (res.IsSuccess)
        {
            // Sync normalized/trimmed values back into UI properties.
            SyncSettingsFromConfig();
            _deviceManager.RefreshTransportSettings();
            ApplyTheme();
            SettingsStatus = "Settings saved securely (atomic write).";
            Raise(nameof(IsTestModeBannerVisible));
            Raise(nameof(SystemStatusText));
            Raise(nameof(AdbStatus));
        }
        else
        {
            SettingsStatus = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
        }
    }

    public void BackupConfig()
    {
        try
        {
            var uniqueName = $"settings-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..4]}.json";
            var backupFile = Path.Combine(_engine.DataDirectory, uniqueName);
            var res = _config.CreateBackup(backupFile);
            if (res.IsSuccess && !string.IsNullOrEmpty(res.Value))
            {
                var shortHash = res.Value.Length >= 12 ? res.Value[..12] : res.Value;
                SettingsStatus = $"Backup saved: {backupFile} (SHA-256: {shortHash}...)";
                AppendConsole($"> {SettingsStatus}", "#4BE07C");
            }
            else
            {
                SettingsStatus = $"ERROR [{res.Error?.Code ?? "BACKUP_FAILED"}]: {res.Error?.Message ?? "Failed to create backup."}";
                AppendConsole($"> {SettingsStatus}", "#F87171");
            }
        }
        catch (Exception ex)
        {
            SettingsStatus = $"ERROR: Failed to create backup — {ex.Message}";
            AppendConsole($"> {SettingsStatus}", "#F87171");
        }
    }

    public void RestoreConfig(string? backupFilePath = null)
    {
        try
        {
            var target = string.IsNullOrWhiteSpace(backupFilePath)
                ? Directory.GetFiles(_engine.DataDirectory, "settings-backup-*.json").OrderByDescending(f => f).FirstOrDefault()
                : backupFilePath;

            if (target is null)
            {
                SettingsStatus = "No backup file found in data directory.";
                AppendConsole($"> {SettingsStatus}", "#FBBF24");
                return;
            }
            var res = _config.RestoreBackup(target);
            if (res.IsSuccess)
            {
                SyncSettingsFromConfig();
                _deviceManager.RefreshTransportSettings();
                RefreshRecentProjects();
                ApplyTheme();
                SettingsStatus = $"Restored from {Path.GetFileName(target)} (SHA-256 verified).";
                AppendConsole($"> {SettingsStatus}", "#4BE07C");
                Raise(nameof(IsTestModeBannerVisible));
                Raise(nameof(SystemStatusText));
                Raise(nameof(AdbStatus));
            }
            else
            {
                SettingsStatus = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
                AppendConsole($"> {SettingsStatus}", "#F87171");
            }
        }
        catch (Exception ex)
        {
            SettingsStatus = $"ERROR: Failed to restore backup — {ex.Message}";
            AppendConsole($"> {SettingsStatus}", "#F87171");
        }
    }

    private void SyncSettingsFromConfig()
    {
        CustomAdbPath = _config.Current.CustomAdbPath;
        CommandTimeoutSeconds = _config.Current.CommandTimeoutSeconds;
        ApkTimeoutSeconds = _config.Current.ApkInstallTimeoutSeconds;
        SerialBaudRate = _config.Current.SerialBaudRate;
        MaintenanceDir = _config.Current.DownloadsDirectory;
        ExplicitTestMode = _config.Current.ExplicitTestModeEnabled;
        IsDarkTheme = _config.Current.Theme == AppThemeMode.Dark;
    }

    public OperationResult<string> ExportLogFile()
    {
        try
        {
            var outPath = Path.Combine(_engine.DataDirectory, $"hqcdma-console-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.log");
            var content = string.Join(Environment.NewLine, ConsoleLines.Select(l => l.Text)) + Environment.NewLine;
            PathSafety.AtomicWriteAllText(outPath, content);
            StatusMessage = $"Console log exported to {outPath}";
            AppendConsole($"> Exported console log to {outPath}", "#4BE07C");
            return OperationResult<string>.Ok(outPath);
        }
        catch (Exception ex)
        {
            var msg = $"Failed to export console log: {ex.Message}";
            StatusMessage = msg;
            AppendConsole($"> ERROR: {msg}", "#F87171");
            return OperationResult<string>.Fail("LOG_EXPORT_FAILED", msg, ex: ex);
        }
    }

    public async Task<OperationResult<HqProjectDocument>?> NewProjectWithPromptAsync(string? name = null)
    {
        if (_isProjectDirty && ConfirmDiscardUnsavedAsync is not null && !await ConfirmDiscardUnsavedAsync())
            return null;
        return NewProject(name);
    }

    public async Task<OperationResult<HqProjectDocument>?> OpenProjectWithPromptAsync(string path)
    {
        if (_isProjectDirty && ConfirmDiscardUnsavedAsync is not null && !await ConfirmDiscardUnsavedAsync())
            return null;
        return OpenProject(path);
    }

    public OperationResult<HqProjectDocument> NewProject(string? name = null)
    {
        var projectName = string.IsNullOrWhiteSpace(name) ? "Untitled Project" : name.Trim();
        var doc = ProjectFileFormat.CreateNew(
            projectName,
            notes: string.Empty,
            referencedPaths: Array.Empty<string>(),
            selectedTab: ActivePage,
            targetPort: SelectedDevice?.Id,
            baudRate: SerialBaudRate);

        _currentProject = doc;
        _currentProjectName = doc.Name;
        _projectNotes = string.Empty;
        _currentProjectPath = null;
        _isProjectDirty = true;
        Raise(nameof(CurrentProject));
        Raise(nameof(CurrentProjectName));
        Raise(nameof(ProjectNotes));
        Raise(nameof(CurrentProjectPath));
        Raise(nameof(IsProjectDirty));
        Raise(nameof(WindowTitle));

        StatusMessage = $"New project created: {doc.Name} (unsaved).";
        AppendConsole($"> New project created: {doc.Name} (use File > Save Project to save .hqproj).", "#56D4E8");
        _logger.Info("Project", $"Created new project: {doc.Name}");
        return OperationResult<HqProjectDocument>.Ok(doc);
    }

    public OperationResult<HqProjectDocument> OpenProject(string path)
    {
        var res = ProjectFileFormat.Load(path);
        if (!res.IsSuccess || res.Value is null)
        {
            var errMsg = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
            StatusMessage = errMsg;
            AppendConsole($"> {errMsg}", "#F87171");
            _logger.Warn("Project", "Failed to open project.", $"{path} | {res.Error.Code}: {res.Error.Message}");
            return res;
        }

        var doc = res.Value;
        var fullPath = Path.GetFullPath(path.Trim());
        _currentProject = doc;
        _currentProjectName = doc.Name;
        _projectNotes = doc.Notes ?? string.Empty;
        _currentProjectPath = fullPath;
        _isProjectDirty = false;

        if (!string.IsNullOrWhiteSpace(doc.SelectedTab))
            ApplyInitialTab(doc.SelectedTab);

        if (doc.BaudRate is int b && SerialDiagnosticsService.IsSupportedBaudRate(b))
            SerialBaudRate = b;

        // Restore saved referenced paths into corresponding tab fields.
        foreach (var rp in doc.ReferencedPaths ?? Array.Empty<string>())
        {
            if (rp.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                ApkPath = rp;
            else if (rp.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                ArchivePath = rp;
            else if (Directory.Exists(rp))
                MaintenanceDir = rp;
        }

        Raise(nameof(CurrentProject));
        Raise(nameof(CurrentProjectName));
        Raise(nameof(ProjectNotes));
        Raise(nameof(CurrentProjectPath));
        Raise(nameof(IsProjectDirty));
        Raise(nameof(WindowTitle));

        _config.AddRecentProject(fullPath);
        RefreshRecentProjects();

        StatusMessage = $"Opened project: {doc.Name} ({Path.GetFileName(fullPath)})";
        AppendConsole($"> Opened project '{doc.Name}' from {fullPath} (v{doc.FormatVersion}).", "#4BE07C");
        _logger.Info("Project", $"Opened project '{doc.Name}'.", fullPath);
        return OperationResult<HqProjectDocument>.Ok(doc);
    }

    public OperationResult<string> SaveProject()
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath))
            return OperationResult<string>.Fail("PROJ_PATH_REQUIRED", "No project file path set. Use Save Project As to choose a .hqproj location.");

        return SaveProjectAs(_currentProjectPath);
    }

    public OperationResult<string> SaveProjectAs(string path)
    {
        var pathCheck = ProjectFileFormat.ValidatePath(path, mustExist: false);
        if (!pathCheck.IsSuccess)
        {
            var errMsg = $"ERROR [{pathCheck.Error!.Code}]: {pathCheck.Error.Message}";
            StatusMessage = errMsg;
            AppendConsole($"> {errMsg}", "#F87171");
            _logger.Error("Project", "Invalid project save path.", $"{path} | {pathCheck.Error.Code}: {pathCheck.Error.Message}");
            return pathCheck;
        }

        var refs = new List<string>();
        void AddUniqueRef(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var t = value.Trim();
            if (!refs.Contains(t, StringComparer.OrdinalIgnoreCase))
                refs.Add(t);
        }

        if (_currentProject?.ReferencedPaths is not null)
        {
            foreach (var existing in _currentProject.ReferencedPaths)
                AddUniqueRef(existing);
        }
        AddUniqueRef(ApkPath);
        AddUniqueRef(ArchivePath);
        AddUniqueRef(MaintenanceDir);

        var nameToSave = string.IsNullOrWhiteSpace(_currentProjectName)
            ? Path.GetFileNameWithoutExtension(pathCheck.Value!)
            : _currentProjectName.Trim();

        var doc = new HqProjectDocument(
            ProjectFileFormat.CurrentFormatVersion,
            string.IsNullOrWhiteSpace(nameToSave) ? "Untitled Project" : nameToSave,
            _currentProject?.CreatedBy ?? (string.IsNullOrWhiteSpace(Environment.UserName) ? "User" : Environment.UserName),
            DateTimeOffset.UtcNow,
            _projectNotes,
            refs,
            ActivePage,
            SelectedDevice?.Id,
            SerialBaudRate);

        var res = ProjectFileFormat.SaveSafe(pathCheck.Value!, doc);
        if (!res.IsSuccess)
        {
            var errMsg = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
            StatusMessage = errMsg;
            AppendConsole($"> {errMsg}", "#F87171");
            _logger.Error("Project", "Failed to save project.", $"{path} | {res.Error.Code}: {res.Error.Message}");
            return res;
        }

        _currentProject = doc;
        _currentProjectName = doc.Name;
        _currentProjectPath = res.Value!;
        _isProjectDirty = false;
        Raise(nameof(CurrentProject));
        Raise(nameof(CurrentProjectName));
        Raise(nameof(CurrentProjectPath));
        Raise(nameof(IsProjectDirty));
        Raise(nameof(WindowTitle));

        _config.AddRecentProject(res.Value!);
        RefreshRecentProjects();

        StatusMessage = $"Project saved: {Path.GetFileName(res.Value!)}";
        AppendConsole($"> Project '{doc.Name}' saved atomically to {res.Value!}.", "#4BE07C");
        _logger.Info("Project", $"Saved project '{doc.Name}'.", res.Value!);
        return res;
    }

    public OperationResult<HqProjectDocument> OpenRecentProject(string path)
    {
        var res = OpenProject(path);
        if (!res.IsSuccess && res.Error?.Code == "PROJ_NOT_FOUND")
        {
            _config.RemoveRecentProject(path);
            RefreshRecentProjects();
            AppendConsole($"> Removed missing file from Recent Projects: {path}", "#FBBF24");
        }
        return res;
    }

    public void ClearRecentProjects()
    {
        _config.ClearRecentProjects();
        RefreshRecentProjects();
        StatusMessage = "Recent projects list cleared.";
        AppendConsole("> Recent projects list cleared.", "#9CA3AF");
    }

    private void MarkProjectDirty()
    {
        if (_currentProject is not null && !_isProjectDirty)
        {
            _isProjectDirty = true;
            Raise(nameof(IsProjectDirty));
            Raise(nameof(WindowTitle));
        }
    }

    private void RefreshRecentProjects()
    {
        PostToUi(() =>
        {
            RecentProjects.Clear();
            foreach (var p in _config.Current.RecentProjects)
                RecentProjects.Add(p);
        });
    }

    private void ClearConsole()
    {
        _logger.ClearInMemory();
        PostToUi(() =>
        {
            Logs.Clear();
            ConsoleLines.Clear();
            WriteStartupBanner();
            StatusMessage = "Console log cleared.";
        });
    }

    private void AppendConsole(string text, string colorHex)
    {
        PostToUi(() =>
        {
            ConsoleLines.Add(new ConsoleLogLine(text, colorHex));
            while (ConsoleLines.Count > 1000) ConsoleLines.RemoveAt(0);
        });
    }

    private static string ColorForLogLevel(LogLevel level) => level switch
    {
        LogLevel.Error => "#F87171",
        LogLevel.Warning => "#FBBF24",
        LogLevel.Debug => "#9CA3AF",
        _ => "#D6DCE0"
    };

    private static void PostToUi(Action action)
    {
        if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
    }

    private void ApplyTheme()
    {
        if (Application.Current is not null)
        {
            var variant = IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
            PostToUi(() => Application.Current.RequestedThemeVariant = variant);
        }
    }

    private void RefreshHistory()
    {
        History.Clear();
        foreach (var h in _history.GetAll()) History.Add(h);
    }

    private void RefreshProfiles()
    {
        DeviceProfiles.Clear();
        foreach (var p in _deviceManager.SavedProfiles) DeviceProfiles.Add(p);
    }

    private void RaiseOperationCanExecuteChanged()
    {
        (ScanDevicesCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RefreshInfoCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ProbeSerialCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RebootDeviceCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (InstallApkCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RunMaintenanceCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (InspectArchiveCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (StartActiveTabCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (CancelOperationCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private void RaisePageVisibility()
    {
        Raise(nameof(IsCdmaPage));
        Raise(nameof(IsNet3g4gPage));
        Raise(nameof(IsSamsungPage));
        Raise(nameof(IsLgPage));
        Raise(nameof(IsAdbPage));
        Raise(nameof(IsSettingsPage));
        Raise(nameof(IsInfoPage));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopTimers();
        _logger.EntryWritten -= _logEntryHandler;
        _deviceManager.HistoryChanged -= _historyChangedHandler;
        _deviceManager.ProfilesChanged -= _profilesChangedHandler;
        try { _activeOpCts?.Cancel(); } catch { /* ignore */ }
        _opGate.Dispose();
    }
}
