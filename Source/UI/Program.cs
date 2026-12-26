using Avalonia;

namespace HQcdma.UI;

internal static class Program
{
    public static string? InitialTab { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
        {
            Console.WriteLine("HQCDMA_SELF_TEST_OK v1.0.0");
            return;
        }

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--tab", StringComparison.OrdinalIgnoreCase))
                InitialTab = args[i + 1];
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
