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
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.ConsoleLines.CollectionChanged += (_, _) =>
                    ConsoleScrollViewer?.ScrollToEnd();
            }
        };
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void Minimize_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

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
