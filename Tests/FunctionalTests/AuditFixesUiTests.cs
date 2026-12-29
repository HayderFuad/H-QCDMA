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

public class AuditFixesUiTests
{
    private sealed class BlockingRunner : IProcessRunner
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<CommandExecutionResult> RunAsync(string executable, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken ct = default)
        {
            Started.TrySetResult();
            using var reg = ct.Register(() => Release.TrySetCanceled(ct));
            try
            {
                await Release.Task.ConfigureAwait(false);
                return new CommandExecutionResult(0, "List of devices attached\n", "", false, 1);
            }
            catch (OperationCanceledException)
            {
                return new CommandExecutionResult(-1, "", "Process canceled.", false, 1, Canceled: true);
            }
        }
    }

    private static (MainWindowViewModel vm, BlockingRunner runner, string dir, StructuredLogger logger) CreateVm()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-afui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var fakeAdb = Path.Combine(dir, OperatingSystem.IsWindows() ? "adb.exe" : "adb");
        File.WriteAllText(fakeAdb, "stub");

        var engine = new AppEngine(dir);
        var logger = new StructuredLogger(Path.Combine(dir, "Logs"));
        var cfg = new ConfigurationManager(dir, logger);
        var s = ConfigurationManager.CreateDefaults(dir);
        s.CustomAdbPath = fakeAdb;
        cfg.Save(s);
        var history = new OperationHistoryStore(dir, logger);
        var profiles = new DeviceProfileStore(dir, logger);
        var runner = new BlockingRunner();
        var dm = new DeviceManagerService(
            new AdbTransport(runner, new AdbProtocolParser(), logger, fakeAdb),
            new SerialPortScanner(logger),
            new ExplicitTestModeTransport(),
            new DownloadsMaintenanceWorkflow(),
            cfg, history, profiles, logger, engine.Errors,
            new UsbDeviceScanner(runner, logger, Path.Combine(dir, "no-sysfs")));

        return (new MainWindowViewModel(engine, logger, cfg, history, dm), runner, dir, logger);
    }

    [Fact]
    public async Task ViewModel_BlocksConcurrentScansAndSupportsCancellation()
    {
        var (vm, runner, dir, logger) = CreateVm();
        try
        {
            var firstScan = vm.ScanDevicesAsync();
            await runner.Started.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(vm.IsBusy);
            Assert.False(vm.ScanDevicesCommand.CanExecute(null));
            Assert.True(vm.CancelOperationCommand.CanExecute(null));

            // Second concurrent scan must be rejected immediately!
            await vm.ScanDevicesAsync();
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("[BUSY]"));

            // Cancel first scan cleanly
            vm.CancelOperationCommand.Execute(null);
            await firstScan.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(vm.IsBusy);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task ViewModel_ValidatesInitialTabAndInspectsArchiveOffUiThread()
    {
        var (vm, runner, dir, logger) = CreateVm();
        runner.Release.TrySetResult();
        try
        {
            Assert.False(vm.ApplyInitialTab("BOGUS_TAB"));
            Assert.Equal("CDMA", vm.ActivePage);
            Assert.True(vm.ApplyInitialTab("settings"));
            Assert.Equal("Settings", vm.ActivePage);

            // Missing zip returns honest async error without throwing
            vm.ArchivePath = Path.Combine(dir, "does_not_exist.zip");
            await vm.InspectArchiveAsync();
            Assert.Contains("ERROR [ZIP_NOT_FOUND]", vm.ArchiveResult);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ViewModel_RestoreConfigRefreshesTransportAndRecentProjects()
    {
        var (vm, runner, dir, logger) = CreateVm();
        runner.Release.TrySetResult();
        try
        {
            var proj = Path.Combine(dir, "one.hqproj");
            vm.NewProject("One");
            Assert.True(vm.SaveProjectAs(proj).IsSuccess);
            Assert.Single(vm.RecentProjects);

            vm.BackupConfig();
            Assert.Contains("Backup saved", vm.SettingsStatus);

            vm.ClearRecentProjects();
            Assert.Empty(vm.RecentProjects);
            vm.CustomAdbPath = "/some/other/adb";
            vm.SaveSettings();

            vm.RestoreConfig();
            Assert.Contains("Restored from", vm.SettingsStatus);
            Assert.Single(vm.RecentProjects);
            Assert.Contains(Path.GetFullPath(proj), vm.RecentProjects);
            Assert.Contains("adb", vm.AdbStatus, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task ViewModel_SaveAndOpenProjectRoundTripReferencedPathsAndPromptDiscard()
    {
        var (vm, runner, dir, logger) = CreateVm();
        runner.Release.TrySetResult();
        try
        {
            var apk = Path.Combine(dir, "sample.apk");
            var zip = Path.Combine(dir, "pack.zip");
            var proj = Path.Combine(dir, "full.hqproj");
            vm.NewProject("Full");
            vm.ApkPath = apk;
            vm.ArchivePath = zip;
            Assert.True(vm.SaveProjectAs(proj).IsSuccess);

            vm.ProjectNotes = "Unsaved edit";
            Assert.True(vm.IsProjectDirty);
            vm.ConfirmDiscardUnsavedAsync = () => Task.FromResult(false);
            var aborted = await vm.NewProjectWithPromptAsync("ShouldAbort");
            Assert.Null(aborted);
            Assert.Equal("Full", vm.CurrentProjectName);

            vm.ApkPath = string.Empty;
            vm.ArchivePath = string.Empty;
            Assert.True(vm.OpenProject(proj).IsSuccess);
            Assert.Equal(apk, vm.ApkPath);
            Assert.Equal(zip, vm.ArchivePath);
        }
        finally
        {
            vm.Dispose();
            logger.Dispose();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SelfTestRunner_ReturnsZeroOnValidDirAndNonZeroOnFailure()
    {
        using var swOk = new StringWriter();
        int okCode = SelfTestRunner.Run(output: swOk);
        Assert.Equal(0, okCode);
        Assert.Contains("HQCDMA_SELF_TEST_OK", swOk.ToString());

        // Passing a file path where a directory is required forces real check failure -> non-zero!
        var filePath = Path.Combine(Path.GetTempPath(), $"hqcdma-blocker-{Guid.NewGuid():N}");
        File.WriteAllText(filePath, "not a directory");
        try
        {
            using var swFail = new StringWriter();
            int failCode = SelfTestRunner.Run(tempRootOverride: filePath, output: swFail);
            Assert.NotEqual(0, failCode);
            Assert.Contains("HQCDMA_SELF_TEST_FAILED", swFail.ToString());
        }
        finally { File.Delete(filePath); }
    }
}
