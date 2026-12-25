using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Security;

namespace HQcdma.UI;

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

    private string _activePage = "Dashboard";
    private string _statusMessage = "Ready";
    private bool _isBusy;
    private string _apkPath = string.Empty;
    private string _apkResult = "Select a .apk file and connect an authorized ADB device.";
    private string _maintenanceDir;
    private bool _maintenanceConfirmedCleanup;
    private string _maintenanceResult = "Dry-run mode is enabled by default. Nothing is deleted without explicit confirmation.";
    private string _archivePath = string.Empty;
    private string _archiveResult = "Enter a ZIP archive path to inspect safely (Zip-Slip & size protected).";
    private string _customAdbPath;
    private bool _explicitTestMode;
    private bool _isDarkTheme;
    private int _commandTimeoutSeconds;
    private int _apkTimeoutSeconds;
    private string _settingsStatus = string.Empty;
    private DeviceInfo? _selectedDevice;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ProductName => AppMetadata.ProductName;
    public string ProductVersion => AppMetadata.Version;
    public string DeveloperName => AppMetadata.DeveloperName;
    public string ProductCopyright => AppMetadata.Copyright;
    public string ProductDescription => AppMetadata.Description;
    public string DataDirectory => _engine.DataDirectory;
    public string AdbStatus => _deviceManager.ResolvedAdbPath ?? "Not detected (configure in Settings)";

    public ObservableCollection<DeviceInfo> Devices { get; } = new();
    public ObservableCollection<LogEntry> Logs { get; } = new();
    public ObservableCollection<OperationRecord> History { get; } = new();
    public ObservableCollection<ArchiveEntryInfo> ArchiveEntries { get; } = new();

    public string ActivePage { get => _activePage; set { if (Set(ref _activePage, value)) RaisePageVisibility(); } }
    public bool IsDashboardPage => ActivePage == "Dashboard";
    public bool IsDevicesPage => ActivePage == "Devices";
    public bool IsApkPage => ActivePage == "Apk";
    public bool IsMaintenancePage => ActivePage == "Maintenance";
    public bool IsArchivePage => ActivePage == "Archive";
    public bool IsLogsPage => ActivePage == "Logs";
    public bool IsHistoryPage => ActivePage == "History";
    public bool IsSettingsPage => ActivePage == "Settings";
    public bool IsAboutPage => ActivePage == "About";

    public string StatusMessage { get => _statusMessage; set => Set(ref _statusMessage, value); }
    public bool IsBusy { get => _isBusy; set => Set(ref _isBusy, value); }
    public string ApkPath { get => _apkPath; set => Set(ref _apkPath, value); }
    public string ApkResult { get => _apkResult; set => Set(ref _apkResult, value); }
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
        ? "No device selected"
        : $"{SelectedDevice.State} — {SelectedDevice.DisplayName}";
    public string SelectedModelText => SelectedDevice?.Model ?? "N/A";
    public string SelectedIdText => SelectedDevice?.Id ?? "N/A";
    public string LastOperationText => _history.GetLatest() is { } op
        ? $"{op.OperationType}: {op.Summary}"
        : "No operations recorded yet.";
    public string SystemStatusText => IsTestModeBannerVisible
        ? "EXPLICIT TEST MODE ACTIVE (SIMULATED)"
        : "Live Mode — Least Privilege (asInvoker)";

    public ICommand NavigateCommand { get; }
    public ICommand ScanDevicesCommand { get; }
    public ICommand RefreshInfoCommand { get; }
    public ICommand InstallApkCommand { get; }
    public ICommand RunMaintenanceCommand { get; }
    public ICommand InspectArchiveCommand { get; }
    public ICommand SaveSettingsCommand { get; }
    public ICommand ClearLogsCommand { get; }
    public ICommand ToggleThemeCommand { get; }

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

        NavigateCommand = new RelayCommand(p => { if (p is string page) ActivePage = page; });
        ScanDevicesCommand = new RelayCommand(_ => _ = ScanDevicesAsync());
        RefreshInfoCommand = new RelayCommand(_ => _ = RefreshInfoAsync());
        InstallApkCommand = new RelayCommand(_ => _ = InstallApkAsync());
        RunMaintenanceCommand = new RelayCommand(_ => _ = RunMaintenanceAsync());
        InspectArchiveCommand = new RelayCommand(_ => InspectArchive());
        SaveSettingsCommand = new RelayCommand(_ => SaveSettings());
        ClearLogsCommand = new RelayCommand(_ => { _logger.ClearInMemory(); Logs.Clear(); StatusMessage = "In-memory logs cleared."; });
        ToggleThemeCommand = new RelayCommand(_ => { IsDarkTheme = !IsDarkTheme; SaveSettings(); });

        foreach (var entry in _logger.GetEntries().Reverse())
            Logs.Add(entry);
        RefreshHistory();

        _logger.EntryWritten += (_, e) => Dispatcher.UIThread.Post(() =>
        {
            Logs.Insert(0, e);
            while (Logs.Count > 500) Logs.RemoveAt(Logs.Count - 1);
        });
        _deviceManager.HistoryChanged += (_, _) => Dispatcher.UIThread.Post(RefreshHistory);
    }

    public async Task ScanDevicesAsync()
    {
        IsBusy = true;
        StatusMessage = "Scanning ADB and serial/COM ports...";
        try
        {
            var res = await _deviceManager.ScanDevicesAsync();
            Dispatcher.UIThread.Post(() =>
            {
                Devices.Clear();
                if (res.Value is not null)
                {
                    foreach (var d in res.Value) Devices.Add(d);
                }
                SelectedDevice = _deviceManager.SelectedDevice;
                Raise(nameof(AdbStatus));
                StatusMessage = $"Scan complete: {Devices.Count} item(s) found.";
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
            var res = await _deviceManager.RefreshSelectedDeviceInfoAsync();
            StatusMessage = res.IsSuccess ? $"Updated info for {res.Value!.DisplayName}" : res.Error!.Message;
            SelectedDevice = _deviceManager.SelectedDevice;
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
        try
        {
            var res = await _deviceManager.InstallApkAsync(ApkPath);
            ApkResult = res.IsSuccess ? res.Value! : $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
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
        try
        {
            var res = await _deviceManager.RunMaintenanceAsync(MaintenanceDir, MaintenanceConfirmedCleanup);
            if (res.IsSuccess && res.Value is not null)
            {
                var s = res.Value;
                MaintenanceResult = $"checked={s.Checked}, verified={s.Verified}, removed={s.Removed}, reclaimed={s.BytesReclaimed} bytes (cleanup={MaintenanceConfirmedCleanup})";
            }
            else
            {
                MaintenanceResult = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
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
        }
        else
        {
            ArchiveResult = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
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
            SerialBaudRate = _config.Current.SerialBaudRate,
            DownloadsDirectory = MaintenanceDir.Trim(),
            ExplicitTestModeEnabled = ExplicitTestMode,
            MaxHistoryEntries = _config.Current.MaxHistoryEntries,
            UiFontSize = _config.Current.UiFontSize
        };

        var res = _config.Save(updated);
        if (res.IsSuccess)
        {
            _deviceManager.RefreshTransportSettings();
            ApplyTheme();
            SettingsStatus = "Settings saved securely (validated & atomic write).";
            Raise(nameof(IsTestModeBannerVisible));
            Raise(nameof(SystemStatusText));
            Raise(nameof(AdbStatus));
        }
        else
        {
            SettingsStatus = $"ERROR [{res.Error!.Code}]: {res.Error.Message}";
        }
    }

    private void ApplyTheme()
    {
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    private void RefreshHistory()
    {
        History.Clear();
        foreach (var h in _history.GetAll()) History.Add(h);
        Raise(nameof(LastOperationText));
    }

    private void RaisePageVisibility()
    {
        Raise(nameof(IsDashboardPage));
        Raise(nameof(IsDevicesPage));
        Raise(nameof(IsApkPage));
        Raise(nameof(IsMaintenancePage));
        Raise(nameof(IsArchivePage));
        Raise(nameof(IsLogsPage));
        Raise(nameof(IsHistoryPage));
        Raise(nameof(IsSettingsPage));
        Raise(nameof(IsAboutPage));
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
