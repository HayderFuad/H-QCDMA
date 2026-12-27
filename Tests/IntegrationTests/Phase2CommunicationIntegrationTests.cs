using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using Xunit;

namespace HQcdma.IntegrationTests;

public class Phase2CommunicationIntegrationTests
{
    [Fact]
    public async Task RealAdbBinary_VersionAndDevicesExecuteCleanlyIfInstalled()
    {
        var logger = new StructuredLogger();
        var runner = new ProcessRunner();
        var adb = new AdbTransport(runner, new AdbProtocolParser(), logger);
        var resolved = adb.ResolveAdbExecutable();
        if (resolved is null)
            return; // Host does not have adb installed; skip real invocation without faking.

        try
        {
            var ver = await adb.CheckVersionAsync();
            Assert.True(ver.IsSuccess, ver.Error?.Message);
            Assert.Contains("Android Debug Bridge", ver.Value!, StringComparison.OrdinalIgnoreCase);

            var list = await adb.EnumerateDevicesAsync();
            Assert.True(list.IsSuccess, list.Error?.Message);
            // Zero physical phones are attached in CI/VM; we only verify real binary invocation succeeded cleanly.
        }
        finally
        {
            // Cleanly stop any adb server daemon spawned by `adb devices -l` so CI runners don't hold open handles.
            try { await runner.RunAsync(resolved, new[] { "kill-server" }, TimeSpan.FromSeconds(5)); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task RealSerialErrorHandling_NonexistentPortReturnsCleanFailure()
    {
        var svc = new SerialDiagnosticsService(new StructuredLogger());
        var nonexistent = OperatingSystem.IsWindows() ? "COM250" : "/dev/ttyUSB250";
        var res = await svc.ProbeAsync(nonexistent, 115200, false, TimeSpan.FromSeconds(2));
        Assert.False(res.IsSuccess);
        Assert.NotNull(res.Error);
        Assert.Contains(res.Error!.Code, new[] { "SERIAL_NOT_FOUND", "SERIAL_IO_ERROR", "SERIAL_ACCESS_DENIED", "SERIAL_ERROR" });
    }

    [Fact]
    public async Task MockedAdb_ReadsExtendedPropertiesChecksStateAndReboots()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var fakeAdb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
            File.WriteAllText(fakeAdb, "stub");

            var runner = new FakeProcessRunner
            {
                Handler = (_, args) =>
                {
                    if (args.SequenceEqual(new[] { "version" }))
                        return new CommandExecutionResult(0, "Android Debug Bridge version 1.0.41\n", "", false, 2);
                    if (args.SequenceEqual(new[] { "devices", "-l" }))
                        return new CommandExecutionResult(0, "List of devices attached\nDEV01\tdevice product:husky model:Pixel_8_Pro\n", "", false, 3);
                    if (args.SequenceEqual(new[] { "-s", "DEV01", "get-state" }))
                        return new CommandExecutionResult(0, "device\n", "", false, 2);
                    if (args.SequenceEqual(new[] { "-s", "DEV01", "shell", "getprop" }))
                        return new CommandExecutionResult(0,
                            "[ro.product.manufacturer]: [Google]\n" +
                            "[ro.product.model]: [Pixel 8 Pro]\n" +
                            "[ro.build.version.release]: [15]\n" +
                            "[ro.build.version.sdk]: [35]\n" +
                            "[ro.build.version.security_patch]: [2026-10-05]\n" +
                            "[ro.hardware]: [husky]\n" +
                            "[ro.board.platform]: [zuma]\n" +
                            "[ro.product.cpu.abi]: [arm64-v8a]\n", "", false, 4);
                    if (args.SequenceEqual(new[] { "-s", "DEV01", "reboot" }))
                        return new CommandExecutionResult(0, "", "", false, 5);
                    return new CommandExecutionResult(1, "", "unexpected", false, 1);
                }
            };

            var logger = new StructuredLogger();
            var adb = new AdbTransport(runner, new AdbProtocolParser(), logger, fakeAdb);
            var ver = await adb.CheckVersionAsync();
            Assert.True(ver.IsSuccess);

            var state = await adb.GetDeviceStateAsync("DEV01");
            Assert.Equal(DeviceConnectionState.Connected, state.Value);

            var cfg = new ConfigurationManager(dir, logger);
            var s = ConfigurationManager.CreateDefaults(dir);
            s.CustomAdbPath = fakeAdb;
            cfg.Save(s);

            var dm = new DeviceManagerService(
                adb, new SerialPortScanner(logger), new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(), cfg,
                new OperationHistoryStore(dir, logger), new DeviceProfileStore(dir),
                logger, new CentralErrorHandler(),
                new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));

            await dm.ScanDevicesAsync();
            var info = await dm.RefreshSelectedDeviceInfoAsync();
            Assert.True(info.IsSuccess);
            Assert.Equal("35", info.Value!.SdkLevel);
            Assert.Equal("2026-10-05", info.Value.SecurityPatch);
            Assert.Equal("husky", info.Value.Hardware);
            Assert.Equal("zuma", info.Value.Platform);
            Assert.Equal("arm64-v8a", info.Value.CpuAbi);

            Assert.False((await dm.RebootSelectedDeviceAsync(userConfirmed: false)).IsSuccess);
            Assert.True((await dm.RebootSelectedDeviceAsync(userConfirmed: true)).IsSuccess);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task DeviceManager_TracksDisconnectionBetweenScans()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-disc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var fakeAdb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
            File.WriteAllText(fakeAdb, "stub");
            bool connected = true;

            var runner = new FakeProcessRunner
            {
                Handler = (_, args) =>
                {
                    if (args.SequenceEqual(new[] { "devices", "-l" }))
                        return new CommandExecutionResult(0, connected ? "List of devices attached\nLOST01\tdevice model:Phone\n" : "List of devices attached\n", "", false, 2);
                    return new CommandExecutionResult(0, "", "", false, 1);
                }
            };

            var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            var s = ConfigurationManager.CreateDefaults(dir);
            s.CustomAdbPath = fakeAdb;
            cfg.Save(s);

            var dm = new DeviceManagerService(
                new AdbTransport(runner, new AdbProtocolParser(), logger, fakeAdb),
                new SerialPortScanner(logger), new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(), cfg,
                new OperationHistoryStore(dir, logger), new DeviceProfileStore(dir),
                logger, new CentralErrorHandler(),
                new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));

            await dm.ScanDevicesAsync();
            Assert.Empty(dm.LastDisconnectedIds);

            connected = false;
            await dm.ScanDevicesAsync();
            Assert.Contains("LOST01", dm.LastDisconnectedIds);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
