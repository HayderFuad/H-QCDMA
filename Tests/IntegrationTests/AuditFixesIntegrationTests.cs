using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using Xunit;

namespace HQcdma.IntegrationTests;

public class AuditFixesIntegrationTests
{
    private sealed class DelayedRunner : IProcessRunner
    {
        private readonly TimeSpan _delay;
        private readonly Func<IReadOnlyList<string>, CommandExecutionResult> _handler;

        public DelayedRunner(TimeSpan delay, Func<IReadOnlyList<string>, CommandExecutionResult> handler)
        {
            _delay = delay;
            _handler = handler;
        }

        public async Task<CommandExecutionResult> RunAsync(string executable, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken ct = default)
        {
            try
            {
                await Task.Delay(_delay, ct).ConfigureAwait(false);
                return _handler(arguments);
            }
            catch (OperationCanceledException)
            {
                return new CommandExecutionResult(-1, string.Empty, "Process canceled.", false, 1, Canceled: true);
            }
        }
    }

    [Fact]
    public async Task ProcessRunner_ReportsCanceledSeparatelyAndCapsOutput()
    {
        var runner = new ProcessRunner(maxOutputChars: 1024);
        string exe = OperatingSystem.IsWindows() ? "cmd.exe" : "sleep";
        string[] args = OperatingSystem.IsWindows() ? new[] { "/c", "ping -n 6 127.0.0.1 >nul" } : new[] { "5" };

        using var cts = new CancellationTokenSource(150);
        var canceled = await runner.RunAsync(exe, args, TimeSpan.FromSeconds(10), cts.Token);
        Assert.True(canceled.Canceled);
        Assert.False(canceled.TimedOut);
        Assert.Equal(-1, canceled.ExitCode);

        // Output cap check
        string bigExe = OperatingSystem.IsWindows() ? "cmd.exe" : "sh";
        string[] bigArgs = OperatingSystem.IsWindows()
            ? new[] { "/c", "for /L %i in (1,1,400) do @echo AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" }
            : new[] { "-c", "i=0; while [ $i -lt 400 ]; do echo AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA; i=$((i+1)); done" };

        var capped = await runner.RunAsync(bigExe, bigArgs, TimeSpan.FromSeconds(5));
        Assert.Contains("[OUTPUT TRUNCATED]", capped.StdOut);
    }

    [Fact]
    public async Task AdbTransport_ReportsCanceledInsteadOfInstallFailed()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-cancel-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var fakeAdb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
            var fakeApk = Path.Combine(dir, "app.apk");
            File.WriteAllText(fakeAdb, "stub");
            File.WriteAllBytes(fakeApk, new byte[] { 1, 2, 3 });

            var runner = new DelayedRunner(TimeSpan.FromSeconds(5), _ => new CommandExecutionResult(0, "Success\n", "", false, 1));
            using var logger = new StructuredLogger();
            var adb = new AdbTransport(runner, new AdbProtocolParser(), logger, fakeAdb);

            using var cts = new CancellationTokenSource(50);
            var res = await adb.InstallApkAsync("SER123", fakeApk, TimeSpan.FromSeconds(10), cts.Token);
            Assert.False(res.IsSuccess);
            Assert.Equal("CANCELED", res.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AdbTransport_FallsBackFromAndroidHomeToAndroidSdkRoot()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-sdk-{Guid.NewGuid():N}");
        var emptyHome = Path.Combine(dir, "empty-sdk");
        var realRoot = Path.Combine(dir, "real-sdk");
        var platformTools = Path.Combine(realRoot, "platform-tools");
        Directory.CreateDirectory(emptyHome);
        Directory.CreateDirectory(platformTools);
        var exeName = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var expectedAdb = Path.Combine(platformTools, exeName);
        File.WriteAllText(expectedAdb, "stub");

        var prevHome = Environment.GetEnvironmentVariable("ANDROID_HOME");
        var prevRoot = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
        var prevPath = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable("ANDROID_HOME", emptyHome);
            Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT", realRoot);
            Environment.SetEnvironmentVariable("PATH", string.Empty);

            using var logger = new StructuredLogger();
            var adb = new AdbTransport(new DelayedRunner(TimeSpan.Zero, _ => new CommandExecutionResult(0, "", "", false, 1)), new AdbProtocolParser(), logger);
            var resolved = adb.ResolveAdbExecutable();
            Assert.Equal(Path.GetFullPath(expectedAdb), resolved);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ANDROID_HOME", prevHome);
            Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT", prevRoot);
            Environment.SetEnvironmentVariable("PATH", prevPath);
            Directory.Delete(dir, true);
        }
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SerialPortScanner_ReadDeviceInfoReturnsUnsupportedInsteadOfFakeOk()
    {
        using var logger = new StructuredLogger();
        var scanner = new SerialPortScanner(logger);
        var port = new DeviceInfo("COM3", "Intel AMT SOL (COM3)", DeviceTransportKind.SerialPort, DeviceConnectionState.Detected);
        var info = await scanner.ReadDeviceInfoAsync(port);
        Assert.False(info.IsSuccess);
        Assert.Equal("UNSUPPORTED_OPERATION", info.Error!.Code);
    }

    [Fact]
    public async Task DeviceManager_RunsScannersConcurrentlyAndLogsWarningsToLogger()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-par-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var fakeAdb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
            File.WriteAllText(fakeAdb, "stub");
            using var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            var s = ConfigurationManager.CreateDefaults(dir);
            s.CustomAdbPath = fakeAdb;
            cfg.Save(s);

            var runner = new DelayedRunner(TimeSpan.Zero, _ => new CommandExecutionResult(1, "", "simulated adb error", false, 1));
            var dm = new DeviceManagerService(
                new AdbTransport(runner, new AdbProtocolParser(), logger, fakeAdb),
                new SerialPortScanner(logger),
                new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(),
                cfg, new OperationHistoryStore(dir, logger), new DeviceProfileStore(dir, logger),
                logger, new CentralErrorHandler(),
                new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));

            await dm.ScanDevicesAsync();
            Assert.Contains(logger.GetEntries(), e => e.Level == LogLevel.Warning && e.Message.Contains("Scan warning:", StringComparison.OrdinalIgnoreCase));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void OperationHistoryStore_DoesNotMutateInMemoryWhenMaxEntriesIsZero()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-hist-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var logger = new StructuredLogger();
            var store = new OperationHistoryStore(dir, logger);
            Assert.True(store.Append(new OperationRecord("1", "Test", "Local", true, "ok", 1, false, DateTimeOffset.UtcNow), maxEntries: 0).IsSuccess);
            Assert.Single(store.GetAll());
        }
        finally { Directory.Delete(dir, true); }
    }
}
