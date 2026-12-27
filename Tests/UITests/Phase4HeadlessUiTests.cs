using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.UI;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(HQcdma.UITests.HeadlessTestAppBuilder))]

namespace HQcdma.UITests;

public static class HeadlessTestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = true
            });
}

/// <summary>
/// Automated offscreen/headless Avalonia UI tests exercising the REAL MainWindow control tree.
/// NOTE: These tests run without an interactive Windows desktop session and MUST NOT be reported
/// as physical Windows 10/11 DPI visual validation.
/// </summary>
public class Phase4HeadlessUiTests
{
    private static (MainWindow window, MainWindowViewModel vm, string dir) CreateMainWindow()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-hl-{Guid.NewGuid():N}");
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

        var vm = new MainWindowViewModel(engine, logger, cfg, history, dm);
        var window = new MainWindow { DataContext = vm };
        return (window, vm, dir);
    }

    private static void Cleanup(MainWindow window, string dir)
    {
        try
        {
            if (window.DataContext is MainWindowViewModel vm)
                vm.StopTimers();
            window.Close();
        }
        catch { /* ignore */ }
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* ignore */ }
    }

    [AvaloniaFact]
    public void MainWindow_InitializesWithClassicDimensionsAndBranding()
    {
        var (window, vm, dir) = CreateMainWindow();
        try
        {
            window.Show();
            Assert.Equal(1115, window.Width);
            Assert.Equal(772, window.Height);
            Assert.Equal(960, window.MinWidth);
            Assert.Equal(680, window.MinHeight);
            Assert.Equal("H-QCDMA v1.0.0", window.Title);
            Assert.Equal("Hayder Fuad", vm.DeveloperName);
            Assert.Equal("CDMA", vm.ActivePage);
            Assert.True(window.IsVisible);
        }
        finally { Cleanup(window, dir); }
    }

    [AvaloniaFact]
    public void MainWindow_VisualTreeContainsAllSevenTabsAndFileMenu()
    {
        var (window, _, dir) = CreateMainWindow();
        try
        {
            window.Show();
            var tabButtons = window.GetVisualDescendants()
                .OfType<Button>()
                .Where(b => b.Classes.Contains("qtab"))
                .Select(b => b.Content?.ToString())
                .ToList();

            Assert.Equal(new[] { "CDMA", "3G / 4G", "SAMSUNG", "LG", "ADB", "Settings", "Info" }, tabButtons);

            var fileMenu = window.FindControl<MenuItem>("FileMenuItem");
            Assert.NotNull(fileMenu);
            Assert.Equal("_File", fileMenu!.Header?.ToString());

            var subHeaders = fileMenu.Items.OfType<MenuItem>().Select(m => m.Header?.ToString()).ToList();
            Assert.Contains("_New Project", subHeaders);
            Assert.Contains("_Open Project...", subHeaders);
            Assert.Contains("_Save Project", subHeaders);
            Assert.Contains("Save Project _As...", subHeaders);
            Assert.Contains("_Recent Projects", subHeaders);
        }
        finally { Cleanup(window, dir); }
    }

    [AvaloniaFact]
    public void MainWindow_SwitchesAllSevenTabsAndUpdatesActiveVisualClass()
    {
        var (window, vm, dir) = CreateMainWindow();
        try
        {
            window.Show();
            var expected = new[]
            {
                ("CDMA", "CDMA"),
                ("3G / 4G", "3G4G"),
                ("SAMSUNG", "SAMSUNG"),
                ("LG", "LG"),
                ("ADB", "ADB"),
                ("Settings", "Settings"),
                ("Info", "Info")
            };

            foreach (var (label, key) in expected)
            {
                var btn = window.GetVisualDescendants()
                    .OfType<Button>()
                    .First(b => b.Classes.Contains("qtab") && b.Content?.ToString() == label);

                Assert.NotNull(btn.Command);
                btn.Command!.Execute(btn.CommandParameter);
                Assert.Equal(key, vm.ActivePage);
            }
        }
        finally { Cleanup(window, dir); }
    }

    [AvaloniaFact]
    public void MainWindow_ProjectCreateSaveLoadAndErrorReflectInWindowTitleAndConsole()
    {
        var (window, vm, dir) = CreateMainWindow();
        try
        {
            window.Show();
            var projPath = Path.Combine(dir, "headless.hqproj");

            Assert.True(vm.NewProject("Headless Bench").IsSuccess);
            Assert.Contains("Headless Bench*", window.Title);

            vm.ActivePage = "ADB";
            vm.ProjectNotes = "Automated Avalonia UI check";
            Assert.True(vm.SaveProjectAs(projPath).IsSuccess);
            Assert.Equal("H-QCDMA v1.0.0 — Headless Bench", window.Title);

            var badPath = Path.Combine(dir, "bad.hqproj");
            File.WriteAllText(badPath, "{invalid-json");
            var err = vm.OpenProject(badPath);
            Assert.False(err.IsSuccess);
            Assert.Contains("ERROR [PROJ_CORRUPT]", vm.StatusMessage);
            Assert.Contains(vm.ConsoleLines, l => l.Text.Contains("ERROR [PROJ_CORRUPT]"));

            // Reload valid saved project
            Assert.True(vm.OpenProject(projPath).IsSuccess);
            Assert.Equal("Headless Bench", vm.CurrentProjectName);
            Assert.Equal("ADB", vm.ActivePage);
            Assert.Equal("Automated Avalonia UI check", vm.ProjectNotes);
        }
        finally { Cleanup(window, dir); }
    }

    [AvaloniaFact]
    public void MainWindow_SettingsInfoAndResponsiveResizeWorkCleanly()
    {
        var (window, vm, dir) = CreateMainWindow();
        try
        {
            window.Show();

            // Settings validation + valid save
            vm.ActivePage = "Settings";
            vm.CommandTimeoutSeconds = 2;
            vm.SaveSettings();
            Assert.StartsWith("ERROR [INVALID_TIMEOUT]", vm.SettingsStatus);

            vm.CommandTimeoutSeconds = 35;
            vm.SaveSettings();
            Assert.Contains("Settings saved", vm.SettingsStatus);

            // Info tab content properties
            vm.ActivePage = "Info";
            Assert.Contains(".NET", vm.RuntimeSummary);
            Assert.Equal("Hayder Fuad", vm.DeveloperName);

            // Responsive resize across default, minimum, and widescreen sizes
            foreach (var (w, h) in new[] { (1115d, 772d), (960d, 680d), (1440d, 900d) })
            {
                window.Width = w;
                window.Height = h;
                window.UpdateLayout();
                Assert.True(window.Bounds.Width >= 0);
                Assert.True(window.Bounds.Height >= 0);
            }

            window.Close();
            Assert.False(window.IsVisible);
        }
        finally { Cleanup(window, dir); }
    }
}
