using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;

namespace HQcdma.Communication;

public sealed record CommandExecutionResult(int ExitCode, string StdOut, string StdErr, bool TimedOut, long DurationMs);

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
/// async piped output capture, timeout handling, and clean termination.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    public async Task<CommandExecutionResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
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
        var stdoutClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) { stdoutClosed.TrySetResult(); return; }
            lock (stdoutLock) { stdoutBuilder.AppendLine(e.Data); }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) { stderrClosed.TrySetResult(); return; }
            lock (stderrLock) { stderrBuilder.AppendLine(e.Data); }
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

            bool timedOut = !ct.IsCancellationRequested;
            return new CommandExecutionResult(-1, string.Empty, timedOut ? "Process timed out." : "Process canceled.", timedOut, sw.ElapsedMilliseconds);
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
    private readonly IProcessRunner _runner;
    private readonly AdbProtocolParser _parser;
    private readonly IAppLogger _logger;
    private string _adbOverride;
    private TimeSpan _timeout;

    public string TransportName => "ADB";
    public bool IsSimulated => false;

    public AdbTransport(IProcessRunner runner, AdbProtocolParser parser, IAppLogger logger, string? adbOverride = null, TimeSpan? timeout = null)
    {
        _runner = runner;
        _parser = parser;
        _logger = logger;
        _adbOverride = adbOverride?.Trim() ?? string.Empty;
        _timeout = timeout ?? TimeSpan.FromSeconds(30);
    }

    public void UpdateSettings(string? adbOverride, TimeSpan timeout)
    {
        _adbOverride = adbOverride?.Trim() ?? string.Empty;
        _timeout = timeout;
    }

    public string? ResolveAdbExecutable()
    {
        if (!string.IsNullOrWhiteSpace(_adbOverride) && File.Exists(_adbOverride))
            return Path.GetFullPath(_adbOverride);

        var exeName = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch { /* skip invalid PATH entry */ }
        }

        // Common Android SDK fallback paths
        var sdk = Environment.GetEnvironmentVariable("ANDROID_HOME") ?? Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(sdk))
        {
            var candidate = Path.Combine(sdk, "platform-tools", exeName);
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }

    public async Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default)
    {
        var adb = ResolveAdbExecutable();
        if (adb is null)
        {
            _logger.Warn("ADB", "adb executable not found on PATH or configured override.");
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("ADB_NOT_FOUND", "ADB executable (adb/adb.exe) was not found. Configure its path in Settings.");
        }

        var res = await _runner.RunAsync(adb, new[] { "devices", "-l" }, _timeout, ct).ConfigureAwait(false);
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

        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "shell", "getprop" }, _timeout, ct).ConfigureAwait(false);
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
        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "reboot" }, _timeout, ct).ConfigureAwait(false);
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

        var res = await _runner.RunAsync(adb, new[] { "version" }, _timeout, ct).ConfigureAwait(false);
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

        var res = await _runner.RunAsync(adb, new[] { "-s", serialCheck.Value!, "get-state" }, _timeout, ct).ConfigureAwait(false);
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
            var ports = SerialPort.GetPortNames()
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(p => new DeviceInfo(
                    Id: p,
                    DisplayName: $"Serial Port ({p})",
                    Transport: DeviceTransportKind.SerialPort,
                    State: DeviceConnectionState.Disconnected,
                    PortOrEndpoint: p,
                    IsSimulatedTestDevice: false))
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
        => Task.FromResult(OperationResult<DeviceInfo>.Ok(target));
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
