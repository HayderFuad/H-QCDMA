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
    public event EventHandler? CanExecuteChanged;
    public RelayCommand(Action<object?> execute) => _execute = execute;
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => _execute(parameter);
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly AppEngine _engine;
    private readonly IAppLogger _logger;
    private readonly ConfigurationManager _config;
    private readonly OperationHistoryStore _history;
    private readonly DeviceManagerService _deviceManager;
    private readonly DispatcherTimer? _clockTimer;

    private string _activePage = "CDMA";
    private string _statusMessage = "Ready.";
    private string _currentClock = DateTime.Now.ToString("d/M/yyyy HH:mm");
    private bool _isBusy;

    // CDMA tab visual reference fields (honestly labeled as restricted/unavailable unless real serial probe)
    private string _pwdPreset = "Default";
    private string _pwdValue = string.Empty;
    private string _spcCode = "000000";
    private string _spcTarget = "NV";
    private string _networkMode = "Automatic (Read-Only)";
    private string _switchMode = "Reset";
    private bool _includeImei;
    private bool _spcPlusInfo;
    private bool _setOffline;
    private bool _ersPolicyman;
    private bool _toggleCdmaLte;
    private bool _toggle3gData;
    private bool _toggleAutoReboot;
    private bool _queryAtiOnProbe;

    // Real functional tabs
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

    public string ProductName => AppMetadata.ProductName;
    public string ProductVersion => AppMetadata.Version;
    public string DeveloperName => AppMetadata.DeveloperName;
    public string ProductCopyright => AppMetadata.Copyright;
    public string ProductDescription => AppMetadata.Description;
    public string WindowTitle => _currentProject is null
        ? $"{AppMetadata.ProductName} v{AppMetadata.Version}"
        : $"{AppMetadata.ProductName} v{AppMetadata.Version} — {_currentProjectName}{(_isProjectDirty ? "*" : string.Empty)}";
    public string DataDirectory => _engine.DataDirectory;
    public string AdbStatus => _deviceManager.ResolvedAdbPath ?? "Not detected (configure in Settings)";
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
    public ObservableCollection<ArchiveEntryInfo> ArchiveEntries { get; } = new();
    public ObservableCollection<string> RecentProjects { get; } = new();

    public IReadOnlyList<string> PwdPresets { get; } = new[] { "Default", "Custom (Restricted)" };
    public IReadOnlyList<string> SpcTargets { get; } = new[] { "NV", "Service (Restricted)" };
    public IReadOnlyList<string> NetworkModes { get; } = new[] { "Automatic (Read-Only)", "LTE / 4G (Restricted)", "CDMA / EVDO (Restricted)", "GSM / WCDMA (Restricted)" };
    public IReadOnlyList<string> SwitchModes { get; } = new[] { "Reset", "Diag Mode (OEM Req.)" };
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
    public bool IsAdbPage => ActivePage.Equals("ADB", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("Devices", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("Apk", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("Maintenance", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("Archive", StringComparison.OrdinalIgnoreCase);
    public bool IsSettingsPage => ActivePage.Equals("Settings", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("History", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("Logs", StringComparison.OrdinalIgnoreCase);
    public bool IsInfoPage => ActivePage.Equals("Info", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("About", StringComparison.OrdinalIgnoreCase)
        || ActivePage.Equals("Dashboard", StringComparison.OrdinalIgnoreCase);

    public string StatusMessage { get => _statusMessage; set => Set(ref _statusMessage, value); }
    public string CurrentClock { get => _currentClock; set => Set(ref _currentClock, value); }
    public bool IsBusy { get => _isBusy; set => Set(ref _isBusy, value); }

    public string PwdPreset { get => _pwdPreset; set => Set(ref _pwdPreset, value); }
    public string PwdValue { get => _pwdValue; set => Set(ref _pwdValue, value); }
    public string SpcCode { get => _spcCode; set => Set(ref _spcCode, value); }
    public string SpcTarget { get => _spcTarget; set => Set(ref _spcTarget, value); }
    public string NetworkMode { get => _networkMode; set => Set(ref _networkMode, value); }
    public string SwitchMode { get => _switchMode; set => Set(ref _switchMode, value); }
    public bool IncludeImei { get => _includeImei; set => Set(ref _includeImei, value); }
    public bool SpcPlusInfo { get => _spcPlusInfo; set => Set(ref _spcPlusInfo, value); }
    public bool SetOffline { get => _setOffline; set => Set(ref _setOffline, value); }
    public bool ErsPolicyman { get => _ersPolicyman; set => Set(ref _ersPolicyman, value); }
    public bool ToggleCdmaLte { get => _toggleCdmaLte; set => Set(ref _toggleCdmaLte, value); }
    public bool Toggle3gData { get => _toggle3gData; set => Set(ref _toggle3gData, value); }
    public bool ToggleAutoReboot { get => _toggleAutoReboot; set => Set(ref _toggleAutoReboot, value); }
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
    public string SelectedModelText => SelectedDevice?.Model ?? "N/A";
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

        NavigateCommand = new RelayCommand(p => { if (p is string page) ActivePage = page; });
        ScanDevicesCommand = new RelayCommand(_ => _ = ScanDevicesAsync());
        RefreshInfoCommand = new RelayCommand(_ => _ = RefreshInfoAsync());
        ProbeSerialCommand = new RelayCommand(_ => _ = ProbeSerialAsync());
        RebootDeviceCommand = new RelayCommand(_ => _ = RebootDeviceAsync());
        InstallApkCommand = new RelayCommand(_ => _ = InstallApkAsync());
        RunMaintenanceCommand = new RelayCommand(_ => _ = RunMaintenanceAsync());
        InspectArchiveCommand = new RelayCommand(_ => InspectArchive());
        SaveSettingsCommand = new RelayCommand(_ => SaveSettings());
        BackupConfigCommand = new RelayCommand(_ => BackupConfig());
        RestoreConfigCommand = new RelayCommand(_ => RestoreConfig());
        ClearLogsCommand = new RelayCommand(_ => ClearConsole());
        RestrictedActionCommand = new RelayCommand(p => ExplainRestrictedOperation(p?.ToString() ?? "Operation"));
        StartActiveTabCommand = new RelayCommand(_ => _ = RunPrimaryStartActionAsync());

        WriteStartupBanner();
        RefreshHistory();
        RefreshRecentProjects();

        _logger.EntryWritten += (_, e) => PostToUi(() =>
        {
            Logs.Insert(0, e);
            while (Logs.Count > 500) Logs.RemoveAt(Logs.Count - 1);
            AppendConsole($"[{e.TimestampUtc.ToLocalTime():HH:mm:ss}] {e.Category}: {e.Message}", ColorForLogLevel(e.Level));
        });
        _deviceManager.HistoryChanged += (_, _) => PostToUi(RefreshHistory);

        if (Application.Current is not null)
        {
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _clockTimer.Tick += (_, _) => CurrentClock = DateTime.Now.ToString("d/M/yyyy HH:mm");
            _clockTimer.Start();
        }
    }

    public void StopTimers() => _clockTimer?.Stop();

    private void WriteStartupBanner()
    {
        ConsoleLines.Add(new ConsoleLogLine($"> ═════════════ ( {AppMetadata.ProductName} v{AppMetadata.Version} ) ═════════════", "#4BE07C"));
        ConsoleLines.Add(new ConsoleLogLine($"> Developer : {AppMetadata.DeveloperName}", "#E6E244"));
        ConsoleLines.Add(new ConsoleLogLine($"> Mode      : {SystemStatusText}", "#56D4E8"));
        ConsoleLines.Add(new ConsoleLogLine($"> ADB       : {AdbStatus}", "#D6DCE0"));
        ConsoleLines.Add(new ConsoleLogLine($"> Policy    : Documented & authorized operations only.", "#E098A4"));
        ConsoleLines.Add(new ConsoleLogLine("> Click the port refresh button (≡) or START to scan real devices.", "#9CA3AF"));
    }

    private async Task RunPrimaryStartActionAsync()
    {
        if (IsCdmaPage || IsNet3g4gPage)
        {
            if (SelectedDevice is { Transport: DeviceTransportKind.SerialPort })
            {
                await ProbeSerialAsync();
            }
            else
            {
                AppendConsole(">> Starting Device & Serial Port Scan...", "#E098A4");
                await ScanDevicesAsync();
                if (SelectedDevice is { Transport: DeviceTransportKind.SerialPort })
                    await ProbeSerialAsync();
                else
                    AppendConsole("> Note: Carrier unlock / NV / SPC / Policyman commands are restricted and unavailable in H-QCDMA.", "#FBBF24");
            }
            return;
        }

        if (IsAdbPage || IsSamsungPage || IsLgPage)
        {
            await ScanDevicesAsync();
            if (SelectedDevice is { Transport: DeviceTransportKind.Adb, State: DeviceConnectionState.Connected }
                or { IsSimulatedTestDevice: true })
            {
                await RefreshInfoAsync();
            }
        }
    }

    private void ExplainRestrictedOperation(string label)
    {
        var msg = $"[UNAVAILABLE] '{label}' requires undocumented/proprietary OEM protocol or is excluded by security policy. H-QCDMA does not simulate fake success.";
        AppendConsole($"> {msg}", "#FBBF24");
        StatusMessage = $"Unavailable: {label} (restricted / undocumented protocol)";
        _logger.Warn("Policy", msg);
    }

    public async Task ScanDevicesAsync()
    {
        IsBusy = true;
        StatusMessage = "Scanning ADB & Serial/COM ports...";
        AppendConsole(">> Scanning ADB devices and Serial/COM ports...", "#E098A4");
        try
        {
            var res = await _deviceManager.ScanDevicesAsync();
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
                    AppendConsole($"  • {d.DisplayName} [{d.Transport}] — {d.State} ({d.Id}){extra}", d.IsSimulatedTestDevice ? "#FBBF24" : "#56D4E8");
                }
            });
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshInfoAsync()
    {
        IsBusy = true;
        try
        {
            if (SelectedDevice is not null)
                AppendConsole($"> PORT : {SelectedDevice.DisplayName} ({SelectedDevice.Id})", "#E6E244");
            AppendConsole(">> Reading authorized device properties...", "#E098A4");
            var res = await _deviceManager.RefreshSelectedDeviceInfoAsync();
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
                AppendConsole($"> ERROR: {res.Error!.Message}", "#F87171");
                StatusMessage = res.Error.Message;
            }
            SelectedDevice = _deviceManager.SelectedDevice;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ProbeSerialAsync()
    {
        IsBusy = true;
        try
        {
            AppendConsole($"> PORT : {SelectedDevice?.Id ?? "(none)"} @ {SerialBaudRate} baud", "#E6E244");
            AppendConsole(">> Opening serial port (read-only diagnostic probe)...", "#E098A4");
            var res = await _deviceManager.ProbeSelectedSerialPortAsync(QueryAtiOnProbe);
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
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RebootDeviceAsync()
    {
        IsBusy = true;
        try
        {
            var res = await _deviceManager.RebootSelectedDeviceAsync(RebootConfirmed);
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
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task InstallApkAsync()
    {
        IsBusy = true;
        ApkResult = "Validating APK and target device...";
        AppendConsole(">> Starting APK Installation...", "#E098A4");
        try
        {
            var res = await _deviceManager.InstallApkAsync(ApkPath);
            ApkResult = res.IsSuccess ? res.Value! : $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
            AppendConsole($"> {ApkResult}", res.IsSuccess ? "#4BE07C" : "#F87171");
            StatusMessage = ApkResult;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RunMaintenanceAsync()
    {
        IsBusy = true;
        AppendConsole(">> Running Downloads Maintenance (SHA-256)...", "#E098A4");
        try
        {
            var res = await _deviceManager.RunMaintenanceAsync(MaintenanceDir, MaintenanceConfirmedCleanup);
            if (res.IsSuccess && res.Value is not null)
            {
                var s = res.Value;
                MaintenanceResult = $"checked={s.Checked}, verified={s.Verified}, removed={s.Removed}, reclaimed={s.BytesReclaimed} bytes (cleanup={MaintenanceConfirmedCleanup})";
                AppendConsole($"> Maintenance finished...OK ({MaintenanceResult})", "#4BE07C");
            }
            else
            {
                MaintenanceResult = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
                AppendConsole($"> {MaintenanceResult}", "#F87171");
            }
            StatusMessage = MaintenanceResult;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void InspectArchive()
    {
        ArchiveEntries.Clear();
        var res = ArchiveInspector.ListZipEntries(ArchivePath);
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
    }

    public void SaveSettings()
    {
        var updated = new AppSettings
        {
            SchemaVersion = AppMetadata.ConfigSchemaVersion,
            Theme = IsDarkTheme ? AppThemeMode.Dark : AppThemeMode.Light,
            CustomAdbPath = CustomAdbPath.Trim(),
            CommandTimeoutSeconds = CommandTimeoutSeconds,
            ApkInstallTimeoutSeconds = ApkTimeoutSeconds,
            SerialBaudRate = SerialBaudRate,
            DownloadsDirectory = MaintenanceDir.Trim(),
            ExplicitTestModeEnabled = ExplicitTestMode,
            MaxHistoryEntries = _config.Current.MaxHistoryEntries,
            UiFontSize = _config.Current.UiFontSize,
            RecentProjects = _config.Current.RecentProjects.ToList()
        };

        var res = _config.Save(updated);
        if (res.IsSuccess)
        {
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
            var backupFile = Path.Combine(_engine.DataDirectory, $"settings-backup-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            var res = _config.CreateBackup(backupFile);
            SettingsStatus = res.IsSuccess ? $"Backup saved: {backupFile} (SHA-256: {res.Value![..12]}...)" : $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
            AppendConsole($"> {SettingsStatus}", res.IsSuccess ? "#4BE07C" : "#F87171");
        }
        catch (Exception ex)
        {
            SettingsStatus = $"ERROR: Failed to create backup — {ex.Message}";
            AppendConsole($"> {SettingsStatus}", "#F87171");
        }
    }

    public void RestoreConfig()
    {
        try
        {
            var latest = Directory.GetFiles(_engine.DataDirectory, "settings-backup-*.json").OrderByDescending(f => f).FirstOrDefault();
            if (latest is null)
            {
                SettingsStatus = "No backup file found in data directory.";
                AppendConsole($"> {SettingsStatus}", "#FBBF24");
                return;
            }
            var res = _config.RestoreBackup(latest);
            if (res.IsSuccess)
            {
                CustomAdbPath = _config.Current.CustomAdbPath;
                CommandTimeoutSeconds = _config.Current.CommandTimeoutSeconds;
                ApkTimeoutSeconds = _config.Current.ApkInstallTimeoutSeconds;
                SerialBaudRate = _config.Current.SerialBaudRate;
                MaintenanceDir = _config.Current.DownloadsDirectory;
                ExplicitTestMode = _config.Current.ExplicitTestModeEnabled;
                IsDarkTheme = _config.Current.Theme == AppThemeMode.Dark;
                SettingsStatus = $"Restored from {Path.GetFileName(latest)} (SHA-256 verified).";
                AppendConsole($"> {SettingsStatus}", "#4BE07C");
                Raise(nameof(IsTestModeBannerVisible));
                Raise(nameof(SystemStatusText));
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

    public OperationResult<string> ExportLogFile()
    {
        try
        {
            var outPath = Path.Combine(_engine.DataDirectory, $"hqcdma-console-{DateTime.Now:yyyyMMdd-HHmmss}.log");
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

        if (!string.IsNullOrWhiteSpace(doc.SelectedTab) &&
            doc.SelectedTab is "CDMA" or "3G4G" or "SAMSUNG" or "LG" or "ADB" or "Settings" or "Info")
        {
            ActivePage = doc.SelectedTab;
        }

        if (doc.BaudRate is int b && SerialDiagnosticsService.IsSupportedBaudRate(b))
            SerialBaudRate = b;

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
        if (_currentProject?.ReferencedPaths is not null)
            refs.AddRange(_currentProject.ReferencedPaths);
        if (!string.IsNullOrWhiteSpace(ApkPath) && !refs.Contains(ApkPath, StringComparer.OrdinalIgnoreCase))
            refs.Add(ApkPath);

        var nameToSave = string.IsNullOrWhiteSpace(_currentProjectName)
            ? Path.GetFileNameWithoutExtension(pathCheck.Value!)
            : _currentProjectName.Trim();

        var doc = new HqProjectDocument(
            ProjectFileFormat.CurrentFormatVersion,
            string.IsNullOrWhiteSpace(nameToSave) ? "Untitled Project" : nameToSave,
            _currentProject?.CreatedBy ?? AppMetadata.DeveloperName,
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
        RecentProjects.Clear();
        foreach (var p in _config.Current.RecentProjects)
            RecentProjects.Add(p);
    }

    private void ClearConsole()
    {
        _logger.ClearInMemory();
        Logs.Clear();
        ConsoleLines.Clear();
        WriteStartupBanner();
        StatusMessage = "Console log cleared.";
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
}
