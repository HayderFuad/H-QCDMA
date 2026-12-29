using System.IO.Compression;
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

public class ViewModelFunctionalTests
{
    private static (MainWindowViewModel vm, StructuredLogger logger, string tempDir) CreateVm()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-fn-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var engine = new AppEngine(dir);
        var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
        var cfg = new ConfigurationManager(dir, logger);
        cfg.Load();
        var history = new OperationHistoryStore(dir, logger);
        var profiles = new DeviceProfileStore(dir);
        var dm = new DeviceManagerService(
            new AdbTransport(new ProcessRunner(), new AdbProtocolParser(), logger),
            new SerialPortScanner(logger),
            new ExplicitTestModeTransport(),
            new DownloadsMaintenanceWorkflow(),
            cfg, history, profiles, logger, engine.Errors);
        return (new MainWindowViewModel(engine, logger, cfg, history, dm), logger, dir);
    }

    [Fact]
    public void NavigationCommands_SwitchAllClassicTabs()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            Assert.Equal("CDMA", vm.ActivePage);
            Assert.True(vm.IsCdmaPage);

            var tabs = new (string key, Func<MainWindowViewModel, bool> check)[]
            {
                ("CDMA", v => v.IsCdmaPage),
                ("3G4G", v => v.IsNet3g4gPage),
                ("SAMSUNG", v => v.IsSamsungPage),
                ("LG", v => v.IsLgPage),
                ("ADB", v => v.IsAdbPage),
                ("Settings", v => v.IsSettingsPage),
                ("Info", v => v.IsInfoPage),
            };
            foreach (var (key, check) in tabs)
            {
                vm.NavigateCommand.Execute(key);
                Assert.Equal(key, vm.ActivePage);
                Assert.True(check(vm));
            }
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void RestrictedControls_NeverSimulateFakeSuccess()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            vm.RestrictedActionCommand.Execute("SPC Send");
            Assert.Contains("Unavailable", vm.StatusMessage);
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("[UNAVAILABLE]") && l.Text.Contains("does not simulate fake success"));
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task RebootDevice_RequiresExplicitConfirmation()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            vm.RebootConfirmed = false;
            await vm.RebootDeviceAsync();
            Assert.Contains("confirmation", vm.StatusMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ArchiveInspector_And_SettingsValidation_Work()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            var zipPath = Path.Combine(dir, "sample.zip");
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                var e = z.CreateEntry("notes.txt");
                using var sw = new StreamWriter(e.Open());
                sw.Write("hi");
            }

            vm.ArchivePath = zipPath;
            vm.InspectArchive();
            Assert.Single(vm.ArchiveEntries);
            Assert.Contains("Inspected 1 entries", vm.ArchiveResult);

            vm.CommandTimeoutSeconds = 2; // invalid (<5)
            vm.SaveSettings();
            Assert.StartsWith("ERROR [INVALID_TIMEOUT]", vm.SettingsStatus);

            vm.CommandTimeoutSeconds = 40;
            vm.ExplicitTestMode = true;
            vm.SaveSettings();
            Assert.Contains("Settings saved", vm.SettingsStatus);
            Assert.True(vm.IsTestModeBannerVisible);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
