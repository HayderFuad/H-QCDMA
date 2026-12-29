using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;

namespace HQcdma.Communication;

public sealed record CommandExecutionResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    bool TimedOut,
    long DurationMs,
    bool Canceled = false);

public interface IProcessRunner
{
    Task<CommandExecutionResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken ct = default);
}

/// <summary>
/// Safe external process runner using ArgumentList (prevents shell command injection),
/// event-based bounded output capture (prevents OOM and daemon pipe deadlocks),
/// explicit Canceled vs TimedOut reporting, and clean tree termination.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    public const int DefaultMaxOutputChars = 4 * 1024 * 1024;
    private readonly int _maxOutputChars;

    public ProcessRunner(int maxOutputChars = DefaultMaxOutputChars)
    {
        _maxOutputChars = Math.Max(1024, maxOutputChars);
    }

    public async Task<CommandExecutionResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        if (ct.IsCancellationRequested)
            return new CommandExecutionResult(-1, string.Empty, "Process canceled before start.", false, sw.ElapsedMilliseconds, Canceled: true);

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (var arg in arguments)
            process.StartInfo.ArgumentList.Add(arg);

        try
        {
            if (!process.Start())
                return new CommandExecutionResult(-1, string.Empty, "Failed to start process.", false, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            return new CommandExecutionResult(-1, string.Empty, ex.Message, false, sw.ElapsedMilliseconds);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        var stdoutBuilder = new StringBuilder();
        var stderrBuilder = new StringBuilder();
        var stdoutLock = new object();
        var stderrLock = new object();
        bool stdoutTruncated = false;
        bool stderrTruncated = false;
        var stdoutClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) { stdoutClosed.TrySetResult(); return; }
            lock (stdoutLock)
            {
                if (stdoutBuilder.Length < _maxOutputChars)
                    stdoutBuilder.AppendLine(e.Data);
                else if (!stdoutTruncated)
                {
                    stdoutTruncated = true;
                    stdoutBuilder.AppendLine("[OUTPUT TRUNCATED]");
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) { stderrClosed.TrySetResult(); return; }
            lock (stderrLock)
            {
                if (stderrBuilder.Length < _maxOutputChars)
                    stderrBuilder.AppendLine(e.Data);
                else if (!stderrTruncated)
                {
                    stderrTruncated = true;
                    stderrBuilder.AppendLine("[OUTPUT TRUNCATED]");
                }
            }
        };

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            // Bound pipe drain to 500ms so background daemons that inherit handles (e.g. adb server) cannot hang callers forever.
            await Task.WhenAny(Task.WhenAll(stdoutClosed.Task, stderrClosed.Task), Task.Delay(500)).ConfigureAwait(false);
            try { process.CancelOutputRead(); } catch { /* ignore */ }
            try { process.CancelErrorRead(); } catch { /* ignore */ }

            string stdout, stderr;
            lock (stdoutLock) { stdout = stdoutBuilder.ToString(); }
            lock (stderrLock) { stderr = stderrBuilder.ToString(); }
            return new CommandExecutionResult(process.ExitCode, stdout, stderr, false, sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { /* ignore kill errors */ }

            try { process.CancelOutputRead(); } catch { /* ignore */ }
            try { process.CancelErrorRead(); } catch { /* ignore */ }

            bool canceled = ct.IsCancellationRequested;
            bool timedOut = !canceled;
            return new CommandExecutionResult(
                -1,
                string.Empty,
                timedOut ? "Process timed out." : "Process canceled.",
                timedOut,
                sw.ElapsedMilliseconds,
                Canceled: canceled);
        }
    }
}

public interface IDeviceTransport
{
    string TransportName { get; }
    bool IsSimulated { get; }
    Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default);
    Task<OperationResult<DeviceInfo>> ReadDeviceInfoAsync(DeviceInfo target, CancellationToken ct = default);
}

public sealed class AdbTransport : IDeviceTransport
{
    private sealed record SettingsSnapshot(string AdbOverride, TimeSpan Timeout);

    private readonly IProcessRunner _runner;
    private readonly AdbProtocolParser _parser;
    private readonly IAppLogger _logger;
    private volatile SettingsSnapshot _settings;

    public string TransportName => "ADB";
    public bool IsSimulated => false;

    public AdbTransport(IProcessRunner runner, AdbProtocolParser parser, IAppLogger logger, string? adbOverride = null, TimeSpan? timeout = null)
    {
        _runner = runner;
        _parser = parser;
        _logger = logger;
        _settings = new SettingsSnapshot(adbOverride?.Trim() ?? string.Empty, timeout ?? TimeSpan.FromSeconds(30));
    }

    public void UpdateSettings(string? adbOverride, TimeSpan timeout)
    {
        _settings = new SettingsSnapshot(adbOverride?.Trim() ?? string.Empty, timeout);
    }

    public string? ResolveAdbExecutable()
    {
        var snap = _settings;
        if (!string.IsNullOrWhiteSpace(snap.AdbOverride) && File.Exists(snap.AdbOverride))
            return Path.GetFullPath(snap.AdbOverride);

        var exeName = OperatingSystem.IsWindows() ? "adb.exe" : "adb";

        foreach (var candidate in GetCandidateAdbPaths(exeName))
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                    return Path.GetFullPath(candidate);
            }
            catch { /* skip invalid candidate */ }
        }
        return null;
    }

    private static IEnumerable<string> GetCandidateAdbPaths(string exeName)
    {
        // 1. App directory / bundled subfolder
        if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
        {
            yield return Path.Combine(AppContext.BaseDirectory, exeName);
            yield return Path.Combine(AppContext.BaseDirectory, "platform-tools", exeName);
        }

        // 2. PATH entries
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            yield return Path.Combine(dir.Trim(), exeName);

        // 3. Check BOTH ANDROID_HOME and ANDROID_SDK_ROOT (falling through if first lacks adb)
        var androidHome = Environment.GetEnvironmentVariable("ANDROID_HOME");
        if (!string.IsNullOrWhiteSpace(androidHome))
            yield return Path.Combine(androidHome.Trim(), "platform-tools", exeName);

        var androidSdkRoot = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(androidSdkRoot))
            yield return Path.Combine(androidSdkRoot.Trim(), "platform-tools", exeName);

        // 4. Standard OS SDK locations
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
            yield return Path.Combine(localAppData, "Android", "Sdk", "platform-tools", exeName);

        if (!OperatingSystem.IsWindows())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
                yield return Path.Combine(home, "Android", "Sdk", "platform-tools", exeName);
            yield return "/opt/android-sdk/platform-tools/adb";
        }
    }

    public async Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
        {
            _logger.Warn("ADB", "adb executable not found on PATH or standard SDK folders.");
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("ADB_NOT_FOUND", "ADB executable (adb/adb.exe) was not found. Configure its path in Settings.");
        }

        var res = await _runner.RunAsync(adb, new[] { "devices", "-l" }, _settings.Timeout, ct).ConfigureAwait(false);
        if (res.Canceled)
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "ADB device enumeration was canceled.");
        if (res.TimedOut)
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("ADB_TIMEOUT", "ADB device enumeration timed out.");
        if (res.ExitCode != 0)
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("ADB_ERROR", "ADB returned an error while listing devices.", res.StdErr);

        var devices = _parser.ParseDevicesOutput(res.StdOut);
        _logger.Info("ADB", $"Enumerated {devices.Count} ADB device(s).", $"elapsed={res.DurationMs}ms");
        return OperationResult<IReadOnlyList<DeviceInfo>>.Ok(devices);
    }

    public async Task<OperationResult<DeviceInfo>> ReadDeviceInfoAsync(DeviceInfo target, CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
            return OperationResult<DeviceInfo>.Fail("ADB_NOT_FOUND", "ADB executable not found.");

        var serialCheck = InputValidator.ValidateDeviceSerial(target.Id);
        if (!serialCheck.IsSuccess)
            return OperationResult<DeviceInfo>.Fail(serialCheck.Error!.Code, serialCheck.Error.Message);

        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "shell", "getprop" }, _settings.Timeout, ct).ConfigureAwait(false);
        if (res.Canceled)
            return OperationResult<DeviceInfo>.Fail("CANCELED", "Reading device properties was canceled.");
        if (res.TimedOut)
            return OperationResult<DeviceInfo>.Fail("ADB_TIMEOUT", "Reading device properties timed out.");
        if (res.ExitCode != 0)
        {
            var errText = $"{res.StdErr} {res.StdOut}".Trim();
            var lower = errText.ToLowerInvariant();
            if (lower.Contains("unauthorized"))
                return OperationResult<DeviceInfo>.Fail("DEVICE_UNAUTHORIZED", "Device is unauthorized. Accept the USB debugging prompt on the device.", errText);
            if (lower.Contains("offline"))
                return OperationResult<DeviceInfo>.Fail("DEVICE_OFFLINE", "Device went offline during operation. Reconnect USB cable and retry.", errText);
            if (lower.Contains("not found") || lower.Contains("no devices") || lower.Contains("closed"))
                return OperationResult<DeviceInfo>.Fail("DEVICE_DISCONNECTED", "Device disconnected while reading properties.", errText);
            return OperationResult<DeviceInfo>.Fail("ADB_GETPROP_FAILED", "Unable to read authorized device properties.", errText);
        }

        var props = _parser.ParseGetPropOutput(res.StdOut);
        props.TryGetValue("ro.product.manufacturer", out var mfg);
        props.TryGetValue("ro.product.model", out var model);
        props.TryGetValue("ro.build.version.release", out var ver);
        props.TryGetValue("ro.build.display.id", out var buildId);
        props.TryGetValue("ro.product.name", out var product);
        props.TryGetValue("ro.build.version.sdk", out var sdk);
        props.TryGetValue("ro.build.version.security_patch", out var secPatch);
        props.TryGetValue("ro.hardware", out var hw);
        props.TryGetValue("ro.board.platform", out var platform);
        props.TryGetValue("ro.product.cpu.abi", out var abi);

        var enriched = target with
        {
            Manufacturer = mfg ?? target.Manufacturer,
            Model = model ?? target.Model,
            AndroidVersion = ver ?? target.AndroidVersion,
            BuildId = buildId ?? target.BuildId,
            Product = product ?? target.Product,
            SdkLevel = sdk,
            SecurityPatch = secPatch,
            Hardware = hw,
            Platform = platform,
            CpuAbi = abi,
            DisplayName = !string.IsNullOrWhiteSpace(model) ? model : target.DisplayName,
            AdditionalProperties = new Dictionary<string, string>(props, StringComparer.OrdinalIgnoreCase)
            {
                ["source"] = "adb getprop (read-only)"
            },
            ObservedAtUtc = DateTimeOffset.UtcNow
        };
        return OperationResult<DeviceInfo>.Ok(enriched);
    }

    public async Task<OperationResult<string>> InstallApkAsync(string serial, string apkPath, TimeSpan installTimeout, CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
            return OperationResult<string>.Fail("ADB_NOT_FOUND", "ADB executable not found. Configure its path in Settings.");

        var serialCheck = InputValidator.ValidateDeviceSerial(serial);
        if (!serialCheck.IsSuccess)
            return OperationResult<string>.Fail(serialCheck.Error!.Code, serialCheck.Error.Message);

        var apkCheck = InputValidator.ValidateApkPath(apkPath);
        if (!apkCheck.IsSuccess)
            return OperationResult<string>.Fail(apkCheck.Error!.Code, apkCheck.Error.Message);

        _logger.Info("ADB", "Starting APK installation.", $"serial={serialCheck.Value}, apk={Path.GetFileName(apkCheck.Value!)}");
        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "install", "-r", apkCheck.Value! }, installTimeout, ct).ConfigureAwait(false);
        if (res.Canceled)
            return OperationResult<string>.Fail("CANCELED", "APK installation was canceled.");
        if (res.TimedOut)
            return OperationResult<string>.Fail("INSTALL_TIMEOUT", "Installation timed out or could not be completed.");

        return _parser.ParseInstallResult(res.ExitCode, res.StdOut, res.StdErr);
    }

    public async Task<OperationResult<string>> RebootAsync(string serial, CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
            return OperationResult<string>.Fail("ADB_NOT_FOUND", "ADB executable not found. Configure its path in Settings.");

        var serialCheck = InputValidator.ValidateDeviceSerial(serial);
        if (!serialCheck.IsSuccess)
            return OperationResult<string>.Fail(serialCheck.Error!.Code, serialCheck.Error.Message);

        _logger.Info("ADB", "Sending reboot command to authorized device.", $"serial={serialCheck.Value}");
        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "reboot" }, _settings.Timeout, ct).ConfigureAwait(false);
        if (res.Canceled)
            return OperationResult<string>.Fail("CANCELED", "Reboot command was canceled.");
        if (res.TimedOut)
            return OperationResult<string>.Fail("ADB_TIMEOUT", "Reboot command timed out.");
        if (res.ExitCode != 0)
            return OperationResult<string>.Fail("ADB_REBOOT_FAILED", "Failed to reboot device.", res.StdErr);

        return OperationResult<string>.Ok("Reboot command sent to authorized ADB device.");
    }

    public async Task<OperationResult<string>> CheckVersionAsync(CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
            return OperationResult<string>.Fail("ADB_NOT_FOUND", "ADB executable (adb/adb.exe) was not found.");

        var res = await _runner.RunAsync(adb, new[] { "version" }, _settings.Timeout, ct).ConfigureAwait(false);
        if (res.Canceled)
            return OperationResult<string>.Fail("CANCELED", "ADB version query was canceled.");
        if (res.TimedOut)
            return OperationResult<string>.Fail("ADB_TIMEOUT", "ADB version query timed out.");

        var parsed = _parser.ParseAdbVersion(res.ExitCode, res.StdOut, res.StdErr);
        if (parsed.IsSuccess)
            _logger.Info("ADB", $"Verified ADB binary: {parsed.Value}");
        return parsed;
    }

    public async Task<OperationResult<DeviceConnectionState>> GetDeviceStateAsync(string serial, CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
            return OperationResult<DeviceConnectionState>.Fail("ADB_NOT_FOUND", "ADB executable not found.");

        var serialCheck = InputValidator.ValidateDeviceSerial(serial);
        if (!serialCheck.IsSuccess)
            return OperationResult<DeviceConnectionState>.Fail(serialCheck.Error!.Code, serialCheck.Error.Message);

        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "get-state" }, _settings.Timeout, ct).ConfigureAwait(false);
        if (res.Canceled)
            return OperationResult<DeviceConnectionState>.Fail("CANCELED", "ADB state query was canceled.");
        if (res.TimedOut)
            return OperationResult<DeviceConnectionState>.Fail("ADB_TIMEOUT", "ADB state query timed out.");

        return OperationResult<DeviceConnectionState>.Ok(_parser.ParseGetStateOutput(res.ExitCode, res.StdOut, res.StdErr));
    }
}

public sealed class SerialPortScanner : IDeviceTransport
{
    private readonly IAppLogger _logger;
    public string TransportName => "Serial / COM Ports";
    public bool IsSimulated => false;

    public SerialPortScanner(IAppLogger logger)
    {
        _logger = logger;
    }

    public Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default)
    {
        try
        {
            var enrichedByPort = new Dictionary<string, (string Friendly, string? Mfg, string? VidPid)>(StringComparer.OrdinalIgnoreCase);
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    foreach (var pnp in WindowsSetupApiEnumerator.EnumeratePresent(ct))
                    {
                        if (!string.Equals(pnp.PnpClass, "Ports", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(pnp.PnpClass, "Modem", StringComparison.OrdinalIgnoreCase))
                            continue;
                        var port = UsbDeviceScanner.ExtractComPortFromName(pnp.FriendlyName);
                        if (!string.IsNullOrWhiteSpace(port))
                            enrichedByPort[port] = (pnp.FriendlyName, string.IsNullOrWhiteSpace(pnp.Manufacturer) ? null : pnp.Manufacturer, UsbDeviceScanner.TryExtractVidPid(pnp.InstanceId));
                    }
                }
                catch (Exception ex)
                {
                    _logger.Warn("Serial", "Unable to enrich COM ports with PnP descriptions.", ex.Message);
                }
            }

            var ports = SerialPort.GetPortNames()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(p =>
                {
                    string display = $"Serial Port ({p})";
                    string? mfg = null;
                    string? vidPid = null;
                    string? desc = null;
                    var extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                    if (enrichedByPort.TryGetValue(p, out var info))
                    {
                        display = info.Friendly;
                        desc = info.Friendly;
                        mfg = info.Mfg;
                        vidPid = info.VidPid;
                        if (info.Friendly.Contains("Active Management Technology", StringComparison.OrdinalIgnoreCase)
                            || info.Friendly.Contains("SOL (", StringComparison.OrdinalIgnoreCase))
                        {
                            extra["portRole"] = "System / Intel AMT SOL (not a mobile phone)";
                        }
                    }

                    return new DeviceInfo(
                        Id: p,
                        DisplayName: display,
                        Transport: DeviceTransportKind.SerialPort,
                        State: DeviceConnectionState.Detected,
                        Manufacturer: mfg,
                        PortOrEndpoint: p,
                        IsSimulatedTestDevice: false,
                        VidPid: vidPid,
                        PnpClass: "Ports",
                        FriendlyDescription: desc,
                        AdditionalProperties: extra);
                })
                .ToArray();

            _logger.Info("Serial", $"Detected {ports.Length} serial/COM port(s).");
            return Task.FromResult(OperationResult<IReadOnlyList<DeviceInfo>>.Ok(ports));
        }
        catch (Exception ex)
        {
            _logger.Warn("Serial", "Serial port enumeration failed on this platform.", ex.Message);
            return Task.FromResult(OperationResult<IReadOnlyList<DeviceInfo>>.Fail("SERIAL_ENUM_FAILED", "Failed to enumerate serial ports.", ex.Message, ex));
        }
    }

    public Task<OperationResult<DeviceInfo>> ReadDeviceInfoAsync(DeviceInfo target, CancellationToken ct = default)
        => Task.FromResult(OperationResult<DeviceInfo>.Fail(
            "UNSUPPORTED_OPERATION",
            "Passive serial port info is unavailable without an explicit read-only AT probe (use 'Probe Selected Serial / COM Port')."));
}

/// <summary>
/// Strictly labeled [TEST MODE] transport used ONLY when the user explicitly turns on Test Mode
/// in Settings because no physical hardware is attached. Never claims to modify a real device.
/// </summary>
public sealed class ExplicitTestModeTransport : IDeviceTransport
{
    public string TransportName => "Explicit Test Mode (Simulated)";
    public bool IsSimulated => true;

    public Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default)
    {
        var list = new[]
        {
            new DeviceInfo(
                Id: "SIM-TEST-001",
                DisplayName: "[TEST MODE] Reference Android Handset",
                Transport: DeviceTransportKind.TestModeSimulated,
                State: DeviceConnectionState.Connected,
                Manufacturer: "Simulated",
                Model: "TestDevice-Alpha",
                AndroidVersion: "14 (Simulated)",
                Product: "hqcdma_test",
                BuildId: "TEST.MODE.ONLY",
                PortOrEndpoint: "sim://TEST-001",
                IsSimulatedTestDevice: true,
                AdditionalProperties: new Dictionary<string, string>
                {
                    ["notice"] = "SIMULATED DATA — NOT A REAL HARDWARE DEVICE"
                })
        };
        return Task.FromResult(OperationResult<IReadOnlyList<DeviceInfo>>.Ok(list));
    }

    public Task<OperationResult<DeviceInfo>> ReadDeviceInfoAsync(DeviceInfo target, CancellationToken ct = default)
        => Task.FromResult(OperationResult<DeviceInfo>.Ok(target with { ObservedAtUtc = DateTimeOffset.UtcNow }));
}
