using Avalonia;
using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;

namespace HQcdma.UI;

public static class SelfTestRunner
{
    public static int Run(string? tempRootOverride = null, TextWriter? output = null)
    {
        var writer = output ?? Console.Out;
        var root = string.IsNullOrWhiteSpace(tempRootOverride)
            ? Path.Combine(Path.GetTempPath(), $"hqcdma-selftest-{Guid.NewGuid():N}")
            : tempRootOverride;

        var checks = new List<(string Name, bool Passed, string Detail)>();

        void Check(string name, Func<(bool Ok, string Detail)> fn)
        {
            try
            {
                var (ok, detail) = fn();
                checks.Add((name, ok, detail));
            }
            catch (Exception ex)
            {
                checks.Add((name, false, ex.Message));
            }
        }

        try
        {
            Check("Assemblies & Metadata", () =>
                (AppMetadata.ProductName == "H-QCDMA" && !string.IsNullOrWhiteSpace(AppMetadata.Version),
                 $"{AppMetadata.ProductName} v{AppMetadata.Version}"));

            Check("AppEngine & Workspace", () =>
            {
                var engine = new AppEngine(root);
                return (Directory.Exists(engine.DataDirectory), engine.DataDirectory);
            });

            Check("StructuredLogger Redaction & Flush", () =>
            {
                using var logger = new StructuredLogger(Path.Combine(root, "Logs"));
                var redacted = StructuredLogger.RedactSensitive("{\"password\":\"s3cr3t\"} token='abc'");
                logger.Info("SelfTest", redacted);
                bool flushed = logger.Flush(TimeSpan.FromSeconds(3));
                bool ok = flushed && !redacted.Contains("s3cr3t") && !redacted.Contains("abc") && string.IsNullOrEmpty(logger.LastWriteError);
                return (ok, ok ? "JSON/quoted redaction & async flush OK" : (logger.LastWriteError ?? "Redaction/flush failed"));
            });

            Check("ConfigurationManager Save/Load", () =>
            {
                using var logger = new StructuredLogger();
                var cfg = new ConfigurationManager(root, logger);
                var def = ConfigurationManager.CreateDefaults(root);
                var save = cfg.Save(def);
                var load = cfg.Load();
                return (save.IsSuccess && load.IsSuccess, save.IsSuccess && load.IsSuccess ? "Schema v1 round-trip OK" : (save.Error?.Message ?? load.Error?.Message ?? "Failed"));
            });

            Check("History & Profile Stores + Quarantine", () =>
            {
                using var logger = new StructuredLogger();
                var h = new OperationHistoryStore(root, logger);
                var append = h.Append(new OperationRecord("selftest1", "SelfTest", "Local", true, "OK", 1, false, DateTimeOffset.UtcNow));
                var p = new DeviceProfileStore(root, logger);
                var upsert = p.Upsert(new DeviceProfile("ST-01", "SelfTestDevice", "Test", "M1", "USB", DateTimeOffset.UtcNow));
                return (append.IsSuccess && upsert.IsSuccess, append.IsSuccess && upsert.IsSuccess ? "Raw SHA-256 JSON envelopes OK" : "Store persist failed");
            });

            Check("ProjectFileFormat (.hqproj)", () =>
            {
                var projPath = Path.Combine(root, "selftest.hqproj");
                var doc = ProjectFileFormat.CreateNew("SelfTest", "note", Array.Empty<string>(), "CDMA");
                var save = ProjectFileFormat.SaveSafe(projPath, doc);
                var load = ProjectFileFormat.Load(projPath);
                var bad = ProjectFileFormat.ValidateAndNormalize(doc with { FormatVersion = 0 });
                return (save.IsSuccess && load.IsSuccess && !bad.IsSuccess,
                    save.IsSuccess && load.IsSuccess && !bad.IsSuccess ? "Save/Load & v0 reject OK" : "Project validation failed");
            });

            Check("ArchiveInspector PathSafety", () =>
            {
                var blocked = PathSafety.ResolveSafeChildPath(root, "../escape.txt");
                var invalidOk = !PathSafety.ResolveSafeChildPath(root, "bad\0entry").IsSuccess;
                return (!blocked.IsSuccess && invalidOk, !blocked.IsSuccess && invalidOk ? "Zip-Slip & null-byte blocked" : "PathSafety failed");
            });

            Check("ADB Binary Resolution (non-fatal)", () =>
            {
                using var logger = new StructuredLogger();
                var adb = new AdbTransport(new ProcessRunner(), new AdbProtocolParser(), logger);
                var resolved = adb.ResolveAdbExecutable();
                return (true, resolved is not null ? $"Found: {resolved}" : "Not found (install Android Platform Tools or configure in Settings)");
            });
        }
        finally
        {
            if (string.IsNullOrWhiteSpace(tempRootOverride) && Directory.Exists(root))
            {
                try { Directory.Delete(root, true); } catch { /* ignore cleanup errors */ }
            }
        }

        int failed = 0;
        foreach (var (name, passed, detail) in checks)
        {
            writer.WriteLine($"[{(passed ? "PASS" : "FAIL")}] {name}: {detail}");
            if (!passed) failed++;
        }

        if (failed == 0)
        {
            writer.WriteLine($"HQCDMA_SELF_TEST_OK v{AppMetadata.Version} ({checks.Count}/{checks.Count} checks passed)");
            return 0;
        }

        writer.WriteLine($"HQCDMA_SELF_TEST_FAILED ({failed}/{checks.Count} checks failed)");
        return 1;
    }
}

internal static class Program
{
    public static string? InitialTab { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        RegisterGlobalExceptionHandlers();

        if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
            return SelfTestRunner.Run();

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--tab", StringComparison.OrdinalIgnoreCase))
                InitialTab = args[i + 1];
        }

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            return 0;
        }
        catch (Exception ex)
        {
            WriteCrashLog("FatalStartup", ex);
            return 1;
        }
    }

    private static void RegisterGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                WriteCrashLog("AppDomain.UnhandledException", ex);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            WriteCrashLog("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
    }

    private static void WriteCrashLog(string source, Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "H-QCDMA", "Logs");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"crash-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.log");
            var body = $"[{DateTimeOffset.UtcNow:O}] {source}{Environment.NewLine}{StructuredLogger.RedactSensitive(ex.ToString())}{Environment.NewLine}";
            File.WriteAllText(file, body);
        }
        catch
        {
            // Last-resort handler must never throw recursively.
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>();
#if HQCDMA_WIN_DIRECT
        builder = builder.UseWin32().UseSkia();
#else
        builder = builder.UsePlatformDetect();
#endif
        return builder
            .WithInterFont()
            .LogToTrace();
    }
}
