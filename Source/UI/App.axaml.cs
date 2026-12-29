using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.DeviceManager;
using HQcdma.Logging;
using HQcdma.Protocols;

namespace HQcdma.UI;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var engine = new AppEngine();
            var logger = new StructuredLogger(Path.Combine(engine.DataDirectory, "Logs"));
            var config = new ConfigurationManager(engine.DataDirectory, logger);
            config.Load();

            RequestedThemeVariant = config.Current.Theme == AppThemeMode.Light
                ? ThemeVariant.Light
                : ThemeVariant.Dark;

            var history = new OperationHistoryStore(engine.DataDirectory, logger);
            var profiles = new DeviceProfileStore(engine.DataDirectory, logger);
            var runner = new ProcessRunner();
            var parser = new AdbProtocolParser();
            var adb = new AdbTransport(runner, parser, logger, config.Current.CustomAdbPath, TimeSpan.FromSeconds(config.Current.CommandTimeoutSeconds));
            var serial = new SerialPortScanner(logger);
            var testTransport = new ExplicitTestModeTransport();
            var maintenance = new DownloadsMaintenanceWorkflow();
            var deviceManager = new DeviceManagerService(adb, serial, testTransport, maintenance, config, history, profiles, logger, engine.Errors);

            logger.Info("App", $"Started {AppMetadata.ProductName} v{AppMetadata.Version} by {AppMetadata.DeveloperName}");

            var vm = new MainWindowViewModel(engine, logger, config, history, deviceManager);
            if (!string.IsNullOrWhiteSpace(Program.InitialTab))
            {
                var normalizedTab = ProjectFileFormat.NormalizeTab(Program.InitialTab);
                if (normalizedTab is not null)
                    vm.ActivePage = normalizedTab;
                else
                    logger.Warn("App", $"Invalid --tab argument '{Program.InitialTab}'; falling back to CDMA.");
            }

            desktop.MainWindow = new MainWindow { DataContext = vm };
            desktop.Exit += (_, _) =>
            {
                vm.Dispose();
                logger.Flush(TimeSpan.FromSeconds(2));
                logger.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
