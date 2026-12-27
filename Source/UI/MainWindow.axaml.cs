using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace HQcdma.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        KeyDown += async (_, e) =>
        {
            if (DataContext is not MainWindowViewModel vm) return;
            var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (!ctrl) return;
            if (e.Key == Key.N) { e.Handled = true; vm.NewProject(); }
            else if (e.Key == Key.O) { e.Handled = true; OpenProject_Click(this, new RoutedEventArgs()); }
            else if (e.Key == Key.S && shift) { e.Handled = true; await SaveProjectAsDialogAsync(vm); }
            else if (e.Key == Key.S) { e.Handled = true; SaveProject_Click(this, new RoutedEventArgs()); }
        };
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.ConsoleLines.CollectionChanged += (_, _) =>
                    ConsoleScrollViewer?.ScrollToEnd();
            }
        };
        Closed += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                vm.StopTimers();
        };
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Control c && (c is Menu || c is MenuItem || c is Button))
            return;
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void Minimize_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private void NewProject_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.NewProject();
    }

    private async void OpenProject_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open H-QCDMA Project",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("H-QCDMA Project (*.hqproj)") { Patterns = new[] { "*.hqproj" } }
            }
        });
        if (files.Count > 0)
            vm.OpenProject(files[0].Path.LocalPath);
    }

    private async void SaveProject_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        if (string.IsNullOrWhiteSpace(vm.CurrentProjectPath))
        {
            await SaveProjectAsDialogAsync(vm);
            return;
        }
        vm.SaveProject();
    }

    private async void SaveProjectAs_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        await SaveProjectAsDialogAsync(vm);
    }

    private async Task SaveProjectAsDialogAsync(MainWindowViewModel vm)
    {
        var suggested = string.IsNullOrWhiteSpace(vm.CurrentProjectName) ? "Untitled" : vm.CurrentProjectName;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save H-QCDMA Project As",
            DefaultExtension = "hqproj",
            SuggestedFileName = $"{suggested}.hqproj",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("H-QCDMA Project (*.hqproj)") { Patterns = new[] { "*.hqproj" } }
            }
        });
        if (file is not null)
            vm.SaveProjectAs(file.Path.LocalPath);
    }

    private void RecentProjectsMenu_SubmenuOpened(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || RecentProjectsMenu is null) return;
        RecentProjectsMenu.Items.Clear();
        if (vm.RecentProjects.Count == 0)
        {
            RecentProjectsMenu.Items.Add(new MenuItem { Header = "(No recent projects)", IsEnabled = false });
            return;
        }

        foreach (var path in vm.RecentProjects)
        {
            var captured = path;
            var item = new MenuItem { Header = $"{Path.GetFileName(captured)} — {captured}" };
            item.Click += (_, _) => vm.OpenRecentProject(captured);
            RecentProjectsMenu.Items.Add(item);
        }
        RecentProjectsMenu.Items.Add(new Separator());
        var clearItem = new MenuItem { Header = "Clear Recent Projects" };
        clearItem.Click += (_, _) => vm.ClearRecentProjects();
        RecentProjectsMenu.Items.Add(clearItem);
    }

    private void ExportLog_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.ExportLogFile();
    }

    private async void BrowseApk_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Android APK Package",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("APK Files") { Patterns = new[] { "*.apk" } } }
        });
        if (files.Count > 0) vm.ApkPath = files[0].Path.LocalPath;
    }

    private async void BrowseZip_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select ZIP Archive",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("ZIP Archives") { Patterns = new[] { "*.zip" } } }
        });
        if (files.Count > 0) vm.ArchivePath = files[0].Path.LocalPath;
    }

    private async void BrowseAdb_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select ADB Executable",
            AllowMultiple = false
        });
        if (files.Count > 0) vm.CustomAdbPath = files[0].Path.LocalPath;
    }

    private async void BrowseMaintenance_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Downloads Directory",
            AllowMultiple = false
        });
        if (folders.Count > 0) vm.MaintenanceDir = folders[0].Path.LocalPath;
    }
}
