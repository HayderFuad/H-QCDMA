using System.Diagnostics;
using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;

namespace HQcdma.DeviceManager;

public sealed class DeviceManagerService
{
    private readonly AdbTransport _adb;
    private readonly SerialPortScanner _serial;
    private readonly ExplicitTestModeTransport _testTransport;
    private readonly DownloadsMaintenanceWorkflow _maintenance;
    private readonly ConfigurationManager _config;
    private readonly OperationHistoryStore _history;
    private readonly DeviceProfileStore _profiles;
    private readonly IAppLogger _logger;
    private readonly IErrorHandler _errors;
    private readonly UsbDeviceScanner _usb;

    private readonly object _stateGate = new();
    private List<DeviceInfo> _devices = new();
    private List<string> _lastDisconnectedIds = new();
    private DeviceInfo? _selectedDevice;

    public event EventHandler? DevicesChanged;
    public event EventHandler? HistoryChanged;

    public IReadOnlyList<DeviceInfo> Devices
    {
        get { lock (_stateGate) { return _devices.ToArray(); } }
    }
    public IReadOnlyList<string> LastDisconnectedIds
    {
        get { lock (_stateGate) { return _lastDisconnectedIds.ToArray(); } }
    }
    public DeviceInfo? SelectedDevice
    {
        get { lock (_stateGate) { return _selectedDevice; } }
    }
    public bool IsTestModeActive => _config.Current.ExplicitTestModeEnabled;
    public string? ResolvedAdbPath => _adb.ResolveAdbExecutable();

    public DeviceManagerService(
        AdbTransport adb,
        SerialPortScanner serial,
        ExplicitTestModeTransport testTransport,
        DownloadsMaintenanceWorkflow maintenance,
        ConfigurationManager config,
        OperationHistoryStore history,
        DeviceProfileStore profiles,
        IAppLogger logger,
        IErrorHandler errors,
        UsbDeviceScanner? usbScanner = null)
    {
        _adb = adb;
        _serial = serial;
        _testTransport = testTransport;
        _maintenance = maintenance;
        _config = config;
        _history = history;
        _profiles = profiles;
        _logger = logger;
        _errors = errors;
        _usb = usbScanner ?? new UsbDeviceScanner(new ProcessRunner(), logger);
    }

    public void RefreshTransportSettings()
    {
        _adb.UpdateSettings(_config.Current.CustomAdbPath, TimeSpan.FromSeconds(_config.Current.CommandTimeoutSeconds));
    }

    public Task<OperationResult<string>> CheckAdbVersionAsync(CancellationToken ct = default)
    {
        RefreshTransportSettings();
        return _adb.CheckVersionAsync(ct);
    }

    public async Task<OperationResult<IReadOnlyList<DeviceInfo>>> ScanDevicesAsync(CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        RefreshTransportSettings();

        HashSet<string> previousConnected;
        lock (_stateGate)
        {
            previousConnected = _devices
                .Where(d => d.State == DeviceConnectionState.Connected && !d.IsSimulatedTestDevice)
                .Select(d => d.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        var discovered = new List<DeviceInfo>();
        var warnings = new List<string>();

        try
        {
            var adbRes = await _adb.EnumerateDevicesAsync(ct).ConfigureAwait(false);
            if (adbRes.IsSuccess && adbRes.Value is not null)
                discovered.AddRange(adbRes.Value);
            else if (adbRes.Error is not null)
                warnings.Add(adbRes.Error.Message);

            var serialRes = await _serial.EnumerateDevicesAsync(ct).ConfigureAwait(false);
            if (serialRes.IsSuccess && serialRes.Value is not null)
                discovered.AddRange(serialRes.Value);
            else if (serialRes.Error is not null)
                warnings.Add(serialRes.Error.Message);

            var usbRes = await _usb.EnumerateDevicesAsync(ct).ConfigureAwait(false);
            if (usbRes.IsSuccess && usbRes.Value is not null)
                discovered.AddRange(usbRes.Value);
            else if (usbRes.Error is not null && usbRes.Error.Code != "USB_SYSFS_UNAVAILABLE")
                warnings.Add(usbRes.Error.Message);

            if (_config.Current.ExplicitTestModeEnabled)
            {
                var simRes = await _testTransport.EnumerateDevicesAsync(ct).ConfigureAwait(false);
                if (simRes.IsSuccess && simRes.Value is not null)
                    discovered.AddRange(simRes.Value);
                _logger.Warn("DeviceManager", "[TEST MODE] Simulated reference device included because Explicit Test Mode is enabled.");
            }
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "Device scan was canceled.");
        }

        var currentIds = discovered.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lostIds = previousConnected.Where(id => !currentIds.Contains(id)).ToList();
        foreach (var lostId in lostIds)
            _logger.Warn("DeviceManager", $"Previously connected device disconnected: {lostId}");

        IReadOnlyList<DeviceInfo> snapshot;
        lock (_stateGate)
        {
            _lastDisconnectedIds = lostIds;
            _devices = discovered;
            if (_selectedDevice is not null)
                _selectedDevice = _devices.FirstOrDefault(d => string.Equals(d.Id, _selectedDevice.Id, StringComparison.OrdinalIgnoreCase));
            _selectedDevice ??= _devices.FirstOrDefault(d => d.Transport == DeviceTransportKind.Adb && d.State == DeviceConnectionState.Connected)
                ?? _devices.FirstOrDefault(d => d.State == DeviceConnectionState.Connected)
                ?? _devices.FirstOrDefault();
            snapshot = _devices.ToArray();
        }

        foreach (var d in snapshot.Where(x => !x.IsSimulatedTestDevice))
        {
            _profiles.Upsert(new DeviceProfile(d.Id, d.DisplayName, d.Manufacturer, d.Model, null, d.ObservedAtUtc));
        }

        RecordOperation("ScanDevices", "All Transports", true,
            warnings.Count == 0
                ? $"Found {snapshot.Count} device/port item(s)." + (lostIds.Count > 0 ? $" Disconnected: {string.Join(", ", lostIds)}" : string.Empty)
                : $"Found {snapshot.Count} item(s) ({warnings.Count} warning(s): {string.Join("; ", warnings)})",
            sw.ElapsedMilliseconds, _config.Current.ExplicitTestModeEnabled);

        DevicesChanged?.Invoke(this, EventArgs.Empty);
        return OperationResult<IReadOnlyList<DeviceInfo>>.Ok(snapshot);
    }

    public async Task<OperationResult<DeviceInfo>> RefreshSelectedDeviceInfoAsync(CancellationToken ct = default)
    {
        DeviceInfo? target;
        lock (_stateGate)
        {
            target = _selectedDevice;
        }
        if (target is null)
            return OperationResult<DeviceInfo>.Fail("NO_DEVICE_SELECTED", "Select a device first.");

        var sw = Stopwatch.StartNew();
        OperationResult<DeviceInfo> res = target.Transport switch
        {
            DeviceTransportKind.Adb => await _adb.ReadDeviceInfoAsync(target, ct).ConfigureAwait(false),
            DeviceTransportKind.TestModeSimulated => await _testTransport.ReadDeviceInfoAsync(target, ct).ConfigureAwait(false),
            _ => await _serial.ReadDeviceInfoAsync(target, ct).ConfigureAwait(false)
        };

        if (res.IsSuccess && res.Value is not null)
        {
            var updated = res.Value;
            lock (_stateGate)
            {
                _selectedDevice = updated;
                var idx = _devices.FindIndex(d => string.Equals(d.Id, updated.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _devices[idx] = updated;
            }
            DevicesChanged?.Invoke(this, EventArgs.Empty);
            RecordOperation("ReadDeviceInfo", updated.Id, true, $"Read info for {updated.DisplayName}.", sw.ElapsedMilliseconds, updated.IsSimulatedTestDevice);
            return res;
        }

        // Reflect live connection loss immediately so the UI never displays stale Connected status.
        var newState = res.Error!.Code switch
        {
            "DEVICE_DISCONNECTED" => DeviceConnectionState.Disconnected,
            "DEVICE_OFFLINE" => DeviceConnectionState.Offline,
            "DEVICE_UNAUTHORIZED" => DeviceConnectionState.Unauthorized,
            _ => (DeviceConnectionState?)null
        };
        if (newState.HasValue)
        {
            lock (_stateGate)
            {
                var updated = target with { State = newState.Value, ObservedAtUtc = DateTimeOffset.UtcNow };
                if (_selectedDevice is not null && string.Equals(_selectedDevice.Id, target.Id, StringComparison.OrdinalIgnoreCase))
                    _selectedDevice = updated;
                var idx = _devices.FindIndex(d => string.Equals(d.Id, target.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _devices[idx] = updated;
                if (newState.Value == DeviceConnectionState.Disconnected && !_lastDisconnectedIds.Contains(target.Id, StringComparer.OrdinalIgnoreCase))
                    _lastDisconnectedIds.Add(target.Id);
            }
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        _errors.Handle(res.Error.Code, res.Error.Message, res.Error.Exception, res.Error.Detail);
        RecordOperation("ReadDeviceInfo", target.Id, false, res.Error.Message, sw.ElapsedMilliseconds, target.IsSimulatedTestDevice, res.Error.Code);
        return res;
    }

    public void SelectDevice(DeviceInfo? device)
    {
        lock (_stateGate)
        {
            _selectedDevice = device;
        }
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<OperationResult<string>> InstallApkAsync(string apkPath, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        if (_selectedDevice is null)
            return OperationResult<string>.Fail("NO_DEVICE_SELECTED", "Connect and select an authorized Android device first.");

        var apkValidation = InputValidator.ValidateApkPath(apkPath);
        if (!apkValidation.IsSuccess)
        {
            RecordOperation("InstallApk", apkPath ?? "(empty)", false, apkValidation.Error!.Message, sw.ElapsedMilliseconds, _selectedDevice.IsSimulatedTestDevice, apkValidation.Error.Code);
            return OperationResult<string>.Fail(apkValidation.Error.Code, apkValidation.Error.Message);
        }

        if (_selectedDevice.IsSimulatedTestDevice)
        {
            var sha = await IntegrityService.ComputeFileSha256HexAsync(apkValidation.Value!, ct).ConfigureAwait(false);
            var msg = $"[TEST MODE] Validated APK ({Path.GetFileName(apkValidation.Value!)}, SHA-256 {sha[..12]}...). No real device was modified.";
            _logger.Warn("APK", msg);
            RecordOperation("InstallApk", _selectedDevice.Id, true, msg, sw.ElapsedMilliseconds, true);
            return OperationResult<string>.Ok(msg);
        }

        if (_selectedDevice.Transport != DeviceTransportKind.Adb)
            return OperationResult<string>.Fail("UNSUPPORTED_TRANSPORT", "APK installation is only supported for connected ADB devices.");
        if (_selectedDevice.State != DeviceConnectionState.Connected)
            return OperationResult<string>.Fail("DEVICE_NOT_READY", $"Device state is {_selectedDevice.State}. Authorize USB debugging and retry.");

        var res = await _adb.InstallApkAsync(_selectedDevice.Id, apkValidation.Value!, TimeSpan.FromSeconds(_config.Current.ApkInstallTimeoutSeconds), ct).ConfigureAwait(false);
        RecordOperation("InstallApk", _selectedDevice.Id, res.IsSuccess,
            res.IsSuccess ? $"Installed {Path.GetFileName(apkValidation.Value!)}" : res.Error!.Message,
            sw.ElapsedMilliseconds, false, res.Error?.Code);
        return res;
    }

    public async Task<OperationResult<MaintenanceSummary>> RunMaintenanceAsync(string directoryPath, bool removeBadFiles, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var res = await _maintenance.RunAsync(directoryPath, null, removeBadFiles, ct).ConfigureAwait(false);
        if (res.IsSuccess && res.Value is not null)
        {
            var s = res.Value;
            var msg = $"Maintenance finished. checked={s.Checked} verified={s.Verified} removed={s.Removed} (dryRun={!removeBadFiles})";
            _logger.Info("Maintenance", msg, directoryPath);
            RecordOperation("Maintenance", directoryPath, true, msg, sw.ElapsedMilliseconds, false);
        }
        else
        {
            RecordOperation("Maintenance", directoryPath, false, res.Error!.Message, sw.ElapsedMilliseconds, false, res.Error.Code);
        }
        return res;
    }

    public async Task<OperationResult<SerialProbeResult>> ProbeSelectedSerialPortAsync(bool queryReadOnlyAti, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        if (_selectedDevice is null)
            return OperationResult<SerialProbeResult>.Fail("NO_PORT_SELECTED", "Select a serial/COM port first.");

        if (_selectedDevice.IsSimulatedTestDevice)
        {
            var sim = new SerialProbeResult(
                _selectedDevice.Id, _config.Current.SerialBaudRate, false, null, null, null, null,
                "[TEST MODE] Simulated device cannot be opened as a physical serial port.");
            RecordOperation("SerialProbe", _selectedDevice.Id, true, sim.Message, sw.ElapsedMilliseconds, true);
            return OperationResult<SerialProbeResult>.Ok(sim);
        }

        if (_selectedDevice.Transport != DeviceTransportKind.SerialPort)
            return OperationResult<SerialProbeResult>.Fail("NOT_SERIAL_PORT", "Selected item is not a serial/COM port.");

        var svc = new SerialDiagnosticsService(_logger);
        var res = await svc.ProbeAsync(
            _selectedDevice.Id,
            _config.Current.SerialBaudRate,
            queryReadOnlyAti,
            TimeSpan.FromSeconds(Math.Min(_config.Current.CommandTimeoutSeconds, 10)),
            ct).ConfigureAwait(false);

        RecordOperation("SerialProbe", _selectedDevice.Id, res.IsSuccess,
            res.IsSuccess ? $"Probed {_selectedDevice.Id} @ {_config.Current.SerialBaudRate} baud." : res.Error!.Message,
            sw.ElapsedMilliseconds, false, res.Error?.Code);
        return res;
    }

    public async Task<OperationResult<string>> RebootSelectedDeviceAsync(bool userConfirmed, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        if (!userConfirmed)
            return OperationResult<string>.Fail("CONFIRMATION_REQUIRED", "Explicit user confirmation is required before rebooting a device.");
        if (_selectedDevice is null)
            return OperationResult<string>.Fail("NO_DEVICE_SELECTED", "Select an authorized ADB device first.");
        if (_selectedDevice.IsSimulatedTestDevice)
        {
            var msg = "[TEST MODE] Reboot skipped — no real hardware device is connected.";
            RecordOperation("RebootDevice", _selectedDevice.Id, true, msg, sw.ElapsedMilliseconds, true);
            return OperationResult<string>.Ok(msg);
        }
        if (_selectedDevice.Transport != DeviceTransportKind.Adb || _selectedDevice.State != DeviceConnectionState.Connected)
            return OperationResult<string>.Fail("DEVICE_NOT_READY", "Reboot requires a connected, authorized ADB device.");

        var res = await _adb.RebootAsync(_selectedDevice.Id, ct).ConfigureAwait(false);
        RecordOperation("RebootDevice", _selectedDevice.Id, res.IsSuccess,
            res.IsSuccess ? "Reboot command sent." : res.Error!.Message,
            sw.ElapsedMilliseconds, false, res.Error?.Code);
        return res;
    }

    private void RecordOperation(string type, string target, bool ok, string summary, long durationMs, bool isTest, string? errCode = null)
    {
        _history.Append(new OperationRecord(
            Guid.NewGuid().ToString("N")[..12],
            type, target, ok, summary, durationMs, isTest, DateTimeOffset.UtcNow, errCode), _config.Current.MaxHistoryEntries);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }
}
