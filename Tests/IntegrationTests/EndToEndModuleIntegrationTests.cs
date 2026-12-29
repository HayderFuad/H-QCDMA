using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using Xunit;

namespace HQcdma.IntegrationTests;

internal sealed class FakeProcessRunner : IProcessRunner
{
    public Func<string, IReadOnlyList<string>, CommandExecutionResult> Handler { get; init; }
        = (_, _) => new CommandExecutionResult(0, string.Empty, string.Empty, false, 1);

    public Task<CommandExecutionResult> RunAsync(string executable, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken ct = default)
        => Task.FromResult(Handler(executable, arguments));
}

public class EndToEndModuleIntegrationTests
{
    [Fact]
    public async Task DeviceManager_ScansReadsInfoAndInstallsApkViaMockedAdb()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-int-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var fakeAdb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
            File.WriteAllText(fakeAdb, "stub");
            var fakeApk = Path.Combine(dir, "sample.apk");
            File.WriteAllBytes(fakeApk, new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x00 });

            var runner = new FakeProcessRunner
            {
                Handler = (_, args) =>
                {
                    if (args.SequenceEqual(new[] { "devices", "-l" }))
                        return new CommandExecutionResult(0, "List of devices attached\nSER001\tdevice product:oriole model:Pixel_6\n", "", false, 4);
                    if (args.SequenceEqual(new[] { "-s", "SER001", "shell", "getprop" }))
                        return new CommandExecutionResult(0, "[ro.product.manufacturer]: [Google]\n[ro.product.model]: [Pixel 6]\n[ro.build.version.release]: [14]\n", "", false, 5);
                    if (args.Contains("install"))
                        return new CommandExecutionResult(0, "Performing Streamed Install\nSuccess\n", "", false, 12);
                    return new CommandExecutionResult(1, "", "unexpected", false, 1);
                }
            };

            var engine = new AppEngine(dir);
            using var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
            var cfg = new ConfigurationManager(dir, logger);
            var s = ConfigurationManager.CreateDefaults(dir);
            s.CustomAdbPath = fakeAdb;
            cfg.Save(s);

            var history = new OperationHistoryStore(dir, logger);
            var profiles = new DeviceProfileStore(dir);
            var dm = new DeviceManagerService(
                new AdbTransport(runner, new AdbProtocolParser(), logger, fakeAdb),
                new SerialPortScanner(logger),
                new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(),
                cfg, history, profiles, logger, engine.Errors);

            var scan = await dm.ScanDevicesAsync();
            Assert.True(scan.IsSuccess);
            Assert.Contains(dm.Devices, d => d.Id == "SER001" && d.State == DeviceConnectionState.Connected);

            var info = await dm.RefreshSelectedDeviceInfoAsync();
            Assert.True(info.IsSuccess);
            Assert.Equal("Google", info.Value!.Manufacturer);
            Assert.Equal("14", info.Value.AndroidVersion);

            var inst = await dm.InstallApkAsync(fakeApk);
            Assert.True(inst.IsSuccess);
            Assert.True(history.GetAll().Count >= 3);
            Assert.Contains(profiles.GetAll(), p => p.Id == "SER001");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task DeviceManager_ExplicitTestModeLabelsEverythingAsSimulated()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-sim-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var fakeApk = Path.Combine(dir, "app.apk");
            File.WriteAllBytes(fakeApk, new byte[] { 1, 2, 3, 4 });

            var engine = new AppEngine(dir);
            var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            var s = ConfigurationManager.CreateDefaults(dir);
            s.ExplicitTestModeEnabled = true;
            cfg.Save(s);

            var history = new OperationHistoryStore(dir, logger);
            var dm = new DeviceManagerService(
                new AdbTransport(new FakeProcessRunner(), new AdbProtocolParser(), logger, "/nonexistent/adb"),
                new SerialPortScanner(logger),
                new ExplicitTestModeTransport(),
                new DownloadsMaintenanceWorkflow(),
                cfg, history, new DeviceProfileStore(dir), logger, engine.Errors);

            await dm.ScanDevicesAsync();
            var sim = Assert.Single(dm.Devices, d => d.IsSimulatedTestDevice);
            Assert.Contains("[TEST MODE]", sim.DisplayName);
            dm.SelectDevice(sim);

            var inst = await dm.InstallApkAsync(fakeApk);
            Assert.True(inst.IsSuccess);
            Assert.Contains("[TEST MODE]", inst.Value!);
            Assert.Contains("No real device was modified", inst.Value!);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
