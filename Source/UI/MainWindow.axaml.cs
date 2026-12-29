using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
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
            try
            {
                var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
                var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                if (!ctrl) return;
                if (e.Key == Key.N) { e.Handled = true; await vm.NewProjectWithPromptAsync(); }
                else if (e.Key == Key.O) { e.Handled = true; await OpenProjectWithDialogAsync(vm); }
                else if (e.Key == Key.S && shift) { e.Handled = true; await SaveProjectAsDialogAsync(vm); }
                else if (e.Key == Key.S) { e.Handled = true; await SaveProjectWithDialogAsync(vm); }
            }
            catch (Exception ex)
            {
                vm.ReportUnexpectedError("KeyboardShortcut", ex);
            }
        };
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.ConfirmDiscardUnsavedAsync = () => ShowConfirmDialogAsync(
                    "Unsaved Project Changes",
                    "The current project has unsaved changes. Discard them and continue?");
                vm.ConsoleLines.CollectionChanged += (_, _) =>
                    ConsoleScrollViewer?.ScrollToEnd();
            }
        };
        Closed += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                vm.Dispose();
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

    private async void NewProject_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try { await vm.NewProjectWithPromptAsync(); }
        catch (Exception ex) { vm.ReportUnexpectedError("NewProject", ex); }
    }

    private async void OpenProject_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try { await OpenProjectWithDialogAsync(vm); }
        catch (Exception ex) { vm.ReportUnexpectedError("OpenProject", ex); }
    }

    private async Task OpenProjectWithDialogAsync(MainWindowViewModel vm)
    {
        if (vm.IsProjectDirty && vm.ConfirmDiscardUnsavedAsync is not null && !await vm.ConfirmDiscardUnsavedAsync())
            return;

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
        try { await SaveProjectWithDialogAsync(vm); }
        catch (Exception ex) { vm.ReportUnexpectedError("SaveProject", ex); }
    }

    private async Task SaveProjectWithDialogAsync(MainWindowViewModel vm)
    {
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
        try { await SaveProjectAsDialogAsync(vm); }
        catch (Exception ex) { vm.ReportUnexpectedError("SaveProjectAs", ex); }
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
            item.Click += async (_, _) =>
            {
                try
                {
                    if (vm.IsProjectDirty && vm.ConfirmDiscardUnsavedAsync is not null && !await vm.ConfirmDiscardUnsavedAsync())
                        return;
                    vm.OpenRecentProject(captured);
                }
                catch (Exception ex) { vm.ReportUnexpectedError("OpenRecentProject", ex); }
            };
            RecentProjectsMenu.Items.Add(item);
        }
        RecentProjectsMenu.Items.Add(new Separator());
        var clearItem = new MenuItem { Header = "Clear Recent Projects" };
        clearItem.Click += (_, _) => vm.ClearRecentProjects();
        RecentProjectsMenu.Items.Add(clearItem);
    }

    private async void RestoreConfig_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select Settings Backup File",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("JSON Backup (*.json)") { Patterns = new[] { "*.json" } } }
            });
            if (files.Count == 0) return;
            var chosen = files[0].Path.LocalPath;
            var confirmed = await ShowConfirmDialogAsync(
                "Restore Configuration Backup",
                $"Replace current settings with backup '{Path.GetFileName(chosen)}'?\nSHA-256 integrity will be verified before applying.");
            if (confirmed)
                vm.RestoreConfig(chosen);
        }
        catch (Exception ex)
        {
            vm.ReportUnexpectedError("RestoreConfig", ex);
        }
    }

    private void ExportLog_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try { vm.ExportLogFile(); }
        catch (Exception ex) { vm.ReportUnexpectedError("ExportLog", ex); }
    }

    private async void BrowseApk_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select Android APK Package",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("APK Files") { Patterns = new[] { "*.apk" } } }
            });
            if (files.Count > 0) vm.ApkPath = files[0].Path.LocalPath;
        }
        catch (Exception ex) { vm.ReportUnexpectedError("BrowseApk", ex); }
    }

    private async void BrowseZip_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select ZIP Archive",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("ZIP Archives") { Patterns = new[] { "*.zip" } } }
            });
            if (files.Count > 0) vm.ArchivePath = files[0].Path.LocalPath;
        }
        catch (Exception ex) { vm.ReportUnexpectedError("BrowseZip", ex); }
    }

    private async void BrowseAdb_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select ADB Executable",
                AllowMultiple = false
            });
            if (files.Count > 0) vm.CustomAdbPath = files[0].Path.LocalPath;
        }
        catch (Exception ex) { vm.ReportUnexpectedError("BrowseAdb", ex); }
    }

    private async void BrowseMaintenance_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select Downloads Directory",
                AllowMultiple = false
            });
            if (folders.Count > 0) vm.MaintenanceDir = folders[0].Path.LocalPath;
        }
        catch (Exception ex) { vm.ReportUnexpectedError("BrowseMaintenance", ex); }
    }

    private async Task<bool> ShowConfirmDialogAsync(string title, string message)
    {
        bool result = false;
        var dialog = new Window
        {
            Title = title,
            Width = 430,
            Height = 165,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.Parse("#2E2F31"))
        };

        var yesBtn = new Button { Content = "Continue", Classes = { "qgreen" }, Width = 96 };
        var noBtn = new Button { Content = "Cancel", Classes = { "qrestricted" }, Width = 96 };
        yesBtn.Click += (_, _) => { result = true; dialog.Close(); };
        noBtn.Click += (_, _) => { result = false; dialog.Close(); };

        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(16),
            Spacing = 14,
            Children =
            {
                new TextBlock { Text = message, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 12.5 },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { noBtn, yesBtn }
                }
            }
        };

        await dialog.ShowDialog(this);
        return result;
    }
}
