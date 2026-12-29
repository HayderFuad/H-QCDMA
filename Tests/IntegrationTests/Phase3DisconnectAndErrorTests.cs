using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using Xunit;

namespace HQcdma.IntegrationTests;

public class Phase3DisconnectAndErrorTests
{
    private sealed class ScriptedRunner : IProcessRunner
    {
        private readonly Func<IReadOnlyList<string>, CommandExecutionResult> _handler;
        public ScriptedRunner(Func<IReadOnlyList<string>, CommandExecutionResult> handler) => _handler = handler;
        public Task<CommandExecutionResult> RunAsync(string executable, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken ct = default)
            => Task.FromResult(_handler(arguments));
    }

    private static string CreateFakeAdb(string dir)
    {
        var adb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
        File.WriteAllText(adb, "stub");
        return adb;
    }

    [Theory]
    [InlineData(1, "", "error: device 'ABC1' not found", false, "DEVICE_DISCONNECTED")]
    [InlineData(1, "", "error: device offline", false, "DEVICE_OFFLINE")]
    [InlineData(1, "", "error: device unauthorized", false, "DEVICE_UNAUTHORIZED")]
    [InlineData(-1, "", "Process timed out.", true, "ADB_TIMEOUT")]
    public async Task AdbTransport_ClassifiesDisconnectOfflineUnauthorizedAndTimeoutOnGetProp(
        int exitCode, string stdout, string stderr, bool timedOut, string expectedCode)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p3i-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var adb = CreateFakeAdb(dir);
            var runner = new ScriptedRunner(_ => new CommandExecutionResult(exitCode, stdout, stderr, timedOut, 15));
            var transport = new AdbTransport(runner, new AdbProtocolParser(), new StructuredLogger(), adb);
            var target = new DeviceInfo("ABC1", "Phone", DeviceTransportKind.Adb, DeviceConnectionState.Connected);

            var res = await transport.ReadDeviceInfoAsync(target);
            Assert.False(res.IsSuccess);
            Assert.Equal(expectedCode, res.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task DeviceManager_UpdatesStateImmediatelyWhenDeviceDisconnectsDuringGetProp()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p3dm-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var adb = CreateFakeAdb(dir);
            using var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
            var cfg = new ConfigurationManager(dir, logger);
            var s = ConfigurationManager.CreateDefaults(dir);
            s.CustomAdbPath = adb;
            cfg.Save(s);

            var runner = new ScriptedRunner(args =>
            {
                if (args.Contains("devices"))
                    return new CommandExecutionResult(0, "List of devices attached\nDROP99\tdevice model:TestPhone\n", "", false, 10);
                if (args.Contains("getprop"))
                    return new CommandExecutionResult(1, "", "error: device 'DROP99' not found", false, 10);
                return new CommandExecutionResult(1, "", "unexpected", false, 1);
            });

            var dm = new DeviceManagerService(
                new AdbTransport(runner, new AdbProtocolParser(), logger, adb),
                new SerialPortScanner(logger),
                new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(),
                cfg, new OperationHistoryStore(dir, logger), new DeviceProfileStore(dir),
                logger, new CentralErrorHandler(),
                new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));

            await dm.ScanDevicesAsync();
            Assert.NotNull(dm.SelectedDevice);
            Assert.Equal(DeviceConnectionState.Connected, dm.SelectedDevice!.State);

            var info = await dm.RefreshSelectedDeviceInfoAsync();
            Assert.False(info.IsSuccess);
            Assert.Equal("DEVICE_DISCONNECTED", info.Error!.Code);
            Assert.Equal(DeviceConnectionState.Disconnected, dm.SelectedDevice!.State);
            Assert.Contains("DROP99", dm.LastDisconnectedIds);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task DeviceManager_TracksUsbDeviceDisconnectionAcrossScans()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p3usb-{Guid.NewGuid():N}");
        var sysfs = Path.Combine(dir, "sysfs");
        var devDir = Path.Combine(sysfs, "1-1");
        Directory.CreateDirectory(devDir);
        File.WriteAllText(Path.Combine(devDir, "idVendor"), "18d1");
        File.WriteAllText(Path.Combine(devDir, "idProduct"), "4ee7");
        File.WriteAllText(Path.Combine(devDir, "product"), "Test USB");

        try
        {
            using var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
            var cfg = new ConfigurationManager(dir, logger);
            cfg.Load();
            var runner = new ScriptedRunner(_ => new CommandExecutionResult(0, "List of devices attached\n", "", false, 5));

            var dm = new DeviceManagerService(
                new AdbTransport(runner, new AdbProtocolParser(), logger, "/nonexistent/adb"),
                new SerialPortScanner(logger),
                new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(),
                cfg, new OperationHistoryStore(dir, logger), new DeviceProfileStore(dir),
                logger, new CentralErrorHandler(),
                new UsbDeviceScanner(runner, logger, sysfs));

            if (!OperatingSystem.IsWindows())
            {
                await dm.ScanDevicesAsync();
                Assert.Contains(dm.Devices, d => d.Transport == DeviceTransportKind.Usb && d.VidPid == "18D1:4EE7");

                Directory.Delete(devDir, true);
                await dm.ScanDevicesAsync();
                Assert.Contains(dm.LastDisconnectedIds, id => id.Contains("18d1:4ee7", StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                // On Windows, USB scanner invokes native SetupAPI; confirm ScanDevicesAsync completes cleanly without throwing.
                var res = await dm.ScanDevicesAsync();
                Assert.True(res.IsSuccess);
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task DeviceManager_HandlesCanceledScanGracefully()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p3c-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
            var cfg = new ConfigurationManager(dir, logger);
            cfg.Load();
            var runner = new ScriptedRunner(_ => new CommandExecutionResult(0, "", "", false, 1));
            var dm = new DeviceManagerService(
                new AdbTransport(runner, new AdbProtocolParser(), logger, "/nonexistent/adb"),
                new SerialPortScanner(logger),
                new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(),
                cfg, new OperationHistoryStore(dir, logger), new DeviceProfileStore(dir),
                logger, new CentralErrorHandler(),
                new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var res = await dm.ScanDevicesAsync(cts.Token);
            // Must never throw unhandled OperationCanceledException
            Assert.NotNull(res);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task ProcessRunner_TimeoutAndCancellationReturnCleanly()
    {
        var runner = new ProcessRunner();
        string exe = OperatingSystem.IsWindows() ? "cmd.exe" : "sleep";
        string[] args = OperatingSystem.IsWindows() ? new[] { "/c", "ping -n 6 127.0.0.1 >nul" } : new[] { "5" };

        var timed = await runner.RunAsync(exe, args, TimeSpan.FromMilliseconds(250));
        Assert.True(timed.TimedOut);
        Assert.Equal(-1, timed.ExitCode);

        using var cts = new CancellationTokenSource(200);
        var canceled = await runner.RunAsync(exe, args, TimeSpan.FromSeconds(10), cts.Token);
        Assert.False(canceled.TimedOut);
        Assert.True(canceled.Canceled);
        Assert.Equal(-1, canceled.ExitCode);
    }
}
