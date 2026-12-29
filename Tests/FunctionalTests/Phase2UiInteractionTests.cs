using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.UI;
using Xunit;

namespace HQcdma.FunctionalTests;

public class Phase2UiInteractionTests
{
    private sealed class NoOpProcessRunner : IProcessRunner
    {
        public Task<CommandExecutionResult> RunAsync(string executable, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken ct = default)
            => Task.FromResult(new CommandExecutionResult(0, "List of devices attached\n", string.Empty, false, 1));
    }

    private static (MainWindowViewModel vm, StructuredLogger logger, string tempDir) CreateVm(bool testMode = false)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-uip2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var engine = new AppEngine(dir);
        var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
        var cfg = new ConfigurationManager(dir, logger);
        var settings = ConfigurationManager.CreateDefaults(dir);
        settings.ExplicitTestModeEnabled = testMode;
        cfg.Save(settings);
        var history = new OperationHistoryStore(dir, logger);
        var profiles = new DeviceProfileStore(dir);
        var runner = new NoOpProcessRunner();
        var dm = new DeviceManagerService(
            new AdbTransport(runner, new AdbProtocolParser(), logger, "/nonexistent/adb"),
            new SerialPortScanner(logger),
            new ExplicitTestModeTransport(),
            new DownloadsMaintenanceWorkflow(),
            cfg, history, profiles, logger, engine.Errors,
            new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));
        return (new MainWindowViewModel(engine, logger, cfg, history, dm), logger, dir);
    }

    [Fact]
    public async Task ScanDevicesAndClearLogs_UpdateConsoleAndBanner()
    {
        var (vm, logger, dir) = CreateVm(testMode: true);
        try
        {
            await vm.ScanDevicesAsync();
            Assert.Contains(vm.Devices, d => d.IsSimulatedTestDevice);
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("Detected"));

            vm.ClearLogsCommand.Execute(null);
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("H-QCDMA v1.0.0"));
            Assert.Equal("Console log cleared.", vm.StatusMessage);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ExportLogFile_WritesRealLogAtomically()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            var res = vm.ExportLogFile();
            Assert.True(res.IsSuccess, res.Error?.Message);
            Assert.True(File.Exists(res.Value!));
            Assert.Contains("H-QCDMA v1.0.0", File.ReadAllText(res.Value!));
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BackupAndRestoreConfig_RoundTripViaViewModel()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            vm.SerialBaudRate = 230400;
            vm.CommandTimeoutSeconds = 55;
            vm.SaveSettings();
            vm.BackupConfig();
            Assert.Contains("Backup saved", vm.SettingsStatus);

            vm.SerialBaudRate = 9600;
            vm.CommandTimeoutSeconds = 15;
            vm.SaveSettings();

            vm.RestoreConfig();
            Assert.Contains("Restored from", vm.SettingsStatus);
            Assert.Equal(230400, vm.SerialBaudRate);
            Assert.Equal(55, vm.CommandTimeoutSeconds);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task ProbeSerial_ReportsHonestErrorWhenNoPortSelected()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            vm.SelectedDevice = null;
            await vm.ProbeSerialAsync();
            Assert.Contains("Select a serial/COM port", vm.StatusMessage);
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("ERROR [NO_PORT_SELECTED]"));
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task RunMaintenance_DryRunPreservesFilesAndLogsSummary()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            var sample = Path.Combine(vm.MaintenanceDir, "test.partial");
            Directory.CreateDirectory(vm.MaintenanceDir);
            File.WriteAllText(sample, "partial-data");

            vm.MaintenanceConfirmedCleanup = false;
            await vm.RunMaintenanceAsync();
            Assert.Contains("checked=1", vm.MaintenanceResult);
            Assert.Contains("removed=0", vm.MaintenanceResult);
            Assert.True(File.Exists(sample));
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
