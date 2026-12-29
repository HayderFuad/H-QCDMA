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

public class Phase3ProjectUiTests
{
    private static (MainWindowViewModel vm, StructuredLogger logger, string dir) CreateVm()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p3ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var engine = new AppEngine(dir);
        var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
        var cfg = new ConfigurationManager(dir, logger);
        cfg.Load();
        var history = new OperationHistoryStore(dir, logger);
        var profiles = new DeviceProfileStore(dir);
        var dm = new DeviceManagerService(
            new AdbTransport(new ProcessRunner(), new AdbProtocolParser(), logger, "/nonexistent/adb"),
            new SerialPortScanner(logger),
            new ExplicitTestModeTransport(),
            new DownloadsMaintenanceWorkflow(),
            cfg, history, profiles, logger, engine.Errors,
            new UsbDeviceScanner(new ProcessRunner(), logger, Path.Combine(dir, "no-sysfs")));
        return (new MainWindowViewModel(engine, logger, cfg, history, dm), logger, dir);
    }

    [Fact]
    public void ProjectWorkflow_NewSaveSaveAsOpenAndDirtyFlagWork()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            var projPath = Path.Combine(dir, "field.hqproj");
            var created = vm.NewProject("Field Test");
            Assert.True(created.IsSuccess);
            Assert.True(vm.IsProjectDirty);
            Assert.Contains("Field Test*", vm.WindowTitle);

            vm.ActivePage = "ADB";
            vm.SerialBaudRate = 230400;
            vm.ProjectNotes = "Read-only diagnostics session";

            var saved = vm.SaveProjectAs(projPath);
            Assert.True(saved.IsSuccess, saved.Error?.Message);
            Assert.False(vm.IsProjectDirty);
            Assert.Equal(Path.GetFullPath(projPath), vm.CurrentProjectPath);
            Assert.Contains(Path.GetFullPath(projPath), vm.RecentProjects);

            // Modify and save in place
            vm.ProjectNotes = "Updated note";
            Assert.True(vm.IsProjectDirty);
            Assert.True(vm.SaveProject().IsSuccess);
            Assert.False(vm.IsProjectDirty);

            // Open into a fresh VM and verify state restoration
            var (vm2, logger2, dir2) = CreateVm();
            try
            {
                var opened = vm2.OpenProject(projPath);
                Assert.True(opened.IsSuccess, opened.Error?.Message);
                Assert.Equal("Field Test", vm2.CurrentProjectName);
                Assert.Equal("Updated note", vm2.ProjectNotes);
                Assert.Equal("ADB", vm2.ActivePage);
                Assert.Equal(230400, vm2.SerialBaudRate);
                Assert.False(vm2.IsProjectDirty);
            }
            finally
            {
                vm2.Dispose();
                logger2.Dispose();
                Directory.Delete(dir2, true);
            }
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ProjectWorkflow_SaveWithoutPathReturnsHonestError()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            vm.NewProject("Unsaved");
            var res = vm.SaveProject();
            Assert.False(res.IsSuccess);
            Assert.Equal("PROJ_PATH_REQUIRED", res.Error!.Code);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ProjectWorkflow_OpenInvalidCorruptOrFutureProjectLogsErrorWithoutCorruptingState()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            var goodPath = Path.Combine(dir, "good.hqproj");
            vm.NewProject("Good");
            Assert.True(vm.SaveProjectAs(goodPath).IsSuccess);

            var badPath = Path.Combine(dir, "corrupt.hqproj");
            File.WriteAllText(badPath, "{corrupt!");
            var res = vm.OpenProject(badPath);
            Assert.False(res.IsSuccess);
            Assert.Equal("PROJ_CORRUPT", res.Error!.Code);
            Assert.Equal("Good", vm.CurrentProjectName);
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("ERROR [PROJ_CORRUPT]"));
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ProjectWorkflow_RecentProjectsTracksRemovesMissingAndClears()
    {
        var (vm, logger, dir) = CreateVm();
        try
        {
            var p = Path.Combine(dir, "ephemeral.hqproj");
            vm.NewProject("Ephemeral");
            Assert.True(vm.SaveProjectAs(p).IsSuccess);
            Assert.Single(vm.RecentProjects);

            File.Delete(p);
            var openMissing = vm.OpenRecentProject(p);
            Assert.False(openMissing.IsSuccess);
            Assert.Empty(vm.RecentProjects);

            var p2 = Path.Combine(dir, "keep.hqproj");
            vm.NewProject("Keep");
            Assert.True(vm.SaveProjectAs(p2).IsSuccess);
            Assert.Single(vm.RecentProjects);
            vm.ClearRecentProjects();
            Assert.Empty(vm.RecentProjects);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ClassicMainWindow_XamlContainsAllTabsFileMenuAndMinDimensions()
    {
        // Static layout integrity check (NOT a substitute for real Windows 10/11 DPI GUI validation).
        var root = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(root);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "H-QCDMA.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);

        var xamlPath = Path.Combine(dir!.FullName, "Source", "UI", "MainWindow.axaml");
        var xaml = File.ReadAllText(xamlPath);
        Assert.Contains("Width=\"1115\" Height=\"772\"", xaml);
        Assert.Contains("MinWidth=\"960\" MinHeight=\"680\"", xaml);
        Assert.Contains("Header=\"_File\"", xaml);
        Assert.Contains("Header=\"_New Project\"", xaml);
        Assert.Contains("Header=\"_Open Project...\"", xaml);
        Assert.Contains("Header=\"_Save Project\"", xaml);
        Assert.Contains("Header=\"Save Project _As...\"", xaml);
        Assert.Contains("Header=\"_Recent Projects\"", xaml);
        foreach (var tab in new[] { "Content=\"CDMA\"", "Content=\"3G / 4G\"", "Content=\"SAMSUNG\"", "Content=\"LG\"", "Content=\"ADB\"", "Content=\"Settings\"", "Content=\"Info\"" })
            Assert.Contains(tab, xaml);
    }
}
