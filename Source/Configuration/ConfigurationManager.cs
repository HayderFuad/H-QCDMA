using System.Text.Json;
using System.Text.Json.Serialization;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Security;

namespace HQcdma.Configuration;

public enum AppThemeMode
{
    Dark,
    Light
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = AppMetadata.ConfigSchemaVersion;
    public AppThemeMode Theme { get; set; } = AppThemeMode.Dark;
    public string CustomAdbPath { get; set; } = string.Empty;
    public int CommandTimeoutSeconds { get; set; } = 30;
    public int ApkInstallTimeoutSeconds { get; set; } = 120;
    public int SerialBaudRate { get; set; } = 115200;
    public string DownloadsDirectory { get; set; } = string.Empty;
    public bool ExplicitTestModeEnabled { get; set; } = false;
    public int MaxHistoryEntries { get; set; } = 500;
    public double UiFontSize { get; set; } = 13.0;
    public List<string> RecentProjects { get; set; } = new();
    public DateTimeOffset LastUpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record ConfigBackupManifest(int SchemaVersion, string Sha256, DateTimeOffset CreatedAtUtc, AppSettings Settings);

public sealed class ConfigurationManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _configPath;
    private readonly IAppLogger _logger;
    private readonly object _gate = new();

    public AppSettings Current { get; private set; }
    public string ConfigPath => _configPath;

    public ConfigurationManager(string dataDirectory, IAppLogger logger)
    {
        _logger = logger;
        Directory.CreateDirectory(dataDirectory);
        _configPath = Path.Combine(dataDirectory, "settings.json");
        Current = CreateDefaults(dataDirectory);
    }

    public static AppSettings CreateDefaults(string dataDirectory) => new()
    {
        SchemaVersion = AppMetadata.ConfigSchemaVersion,
        Theme = AppThemeMode.Dark,
        DownloadsDirectory = Path.Combine(dataDirectory, "Downloads"),
        CommandTimeoutSeconds = 30,
        ApkInstallTimeoutSeconds = 120,
        SerialBaudRate = 115200,
        ExplicitTestModeEnabled = false,
        MaxHistoryEntries = 500,
        UiFontSize = 13.0,
        LastUpdatedUtc = DateTimeOffset.UtcNow
    };

    public OperationResult<AppSettings> Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_configPath))
            {
                Current = CreateDefaults(Path.GetDirectoryName(_configPath)!);
                var saveRes = Save(Current);
                return saveRes.IsSuccess
                    ? OperationResult<AppSettings>.Ok(Current)
                    : OperationResult<AppSettings>.Fail(saveRes.Error!.Code, saveRes.Error.Message);
            }

            try
            {
                var json = File.ReadAllText(_configPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is null)
                    throw new InvalidDataException("Configuration JSON deserialized to null.");

                Migrate(loaded);
                var validation = Validate(loaded);
                if (!validation.IsSuccess)
                {
                    _logger.Warn("Config", "Invalid settings detected; normalizing defaults.", validation.Error!.Message);
                    loaded = Normalize(loaded);
                }

                Current = loaded;
                _logger.Info("Config", "Configuration loaded.", _configPath);
                return OperationResult<AppSettings>.Ok(Current);
            }
            catch (Exception ex)
            {
                QuarantineCorruptFile(_configPath);
                Current = CreateDefaults(Path.GetDirectoryName(_configPath)!);
                Save(Current);
                _logger.Error("Config", "Corrupt configuration quarantined and reset to defaults.", ex.Message);
                return OperationResult<AppSettings>.Fail("CONFIG_CORRUPT_RESET", "Configuration file was corrupt and reset to safe defaults.", ex.Message, ex);
            }
        }
    }

    public OperationResult Save(AppSettings settings)
    {
        lock (_gate)
        {
            var validation = Validate(settings);
            if (!validation.IsSuccess)
                return validation;

            try
            {
                settings.SchemaVersion = AppMetadata.ConfigSchemaVersion;
                settings.LastUpdatedUtc = DateTimeOffset.UtcNow;
                Directory.CreateDirectory(settings.DownloadsDirectory);
                var json = JsonSerializer.Serialize(settings, JsonOptions);
                PathSafety.AtomicWriteAllText(_configPath, json);
                Current = settings;
                _logger.Info("Config", "Configuration saved.", _configPath);
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                _logger.Error("Config", "Failed to save configuration.", ex.Message);
                return OperationResult.Fail("CONFIG_SAVE_FAILED", "Failed to save configuration.", ex.Message, ex);
            }
        }
    }

    public OperationResult<string> CreateBackup(string backupFilePath)
    {
        lock (_gate)
        {
            try
            {
                var payload = JsonSerializer.Serialize(Current, JsonOptions);
                var manifest = new ConfigBackupManifest(
                    AppMetadata.ConfigSchemaVersion,
                    IntegrityService.ComputeStringSha256Hex(payload),
                    DateTimeOffset.UtcNow,
                    Current);
                PathSafety.AtomicWriteAllText(backupFilePath, JsonSerializer.Serialize(manifest, JsonOptions));
                _logger.Info("Config", "Configuration backup created.", backupFilePath);
                return OperationResult<string>.Ok(manifest.Sha256);
            }
            catch (Exception ex)
            {
                return OperationResult<string>.Fail("CONFIG_BACKUP_FAILED", "Failed to create configuration backup.", ex.Message, ex);
            }
        }
    }

    public OperationResult RestoreBackup(string backupFilePath)
    {
        lock (_gate)
        {
            if (!File.Exists(backupFilePath))
                return OperationResult.Fail("BACKUP_NOT_FOUND", "Backup file not found.");

            try
            {
                var json = File.ReadAllText(backupFilePath);
                var manifest = JsonSerializer.Deserialize<ConfigBackupManifest>(json, JsonOptions);
                if (manifest?.Settings is null)
                    return OperationResult.Fail("BACKUP_INVALID", "Backup file format is invalid.");

                var payload = JsonSerializer.Serialize(manifest.Settings, JsonOptions);
                var computed = IntegrityService.ComputeStringSha256Hex(payload);
                if (!IntegrityService.FixedTimeHexEquals(manifest.Sha256, computed))
                    return OperationResult.Fail("BACKUP_HASH_MISMATCH", "Backup integrity check (SHA-256) failed.");

                Migrate(manifest.Settings);
                return Save(manifest.Settings);
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("BACKUP_RESTORE_FAILED", "Failed to restore configuration backup.", ex.Message, ex);
            }
        }
    }

    public static OperationResult Validate(AppSettings s)
    {
        if (s.CommandTimeoutSeconds is < 5 or > 300)
            return OperationResult.Fail("INVALID_TIMEOUT", "Command timeout must be between 5 and 300 seconds.");
        if (s.ApkInstallTimeoutSeconds is < 15 or > 600)
            return OperationResult.Fail("INVALID_APK_TIMEOUT", "APK install timeout must be between 15 and 600 seconds.");
        if (s.SerialBaudRate is not (9600 or 19200 or 38400 or 57600 or 115200 or 230400 or 460800 or 921600))
            return OperationResult.Fail("INVALID_BAUD", "Unsupported serial baud rate.");
        if (s.MaxHistoryEntries is < 10 or > 10000)
            return OperationResult.Fail("INVALID_HISTORY_LIMIT", "Max history entries must be between 10 and 10,000.");
        if (s.UiFontSize is < 10.0 or > 20.0)
            return OperationResult.Fail("INVALID_FONT_SIZE", "UI font size must be between 10 and 20.");
        if (string.IsNullOrWhiteSpace(s.DownloadsDirectory))
            return OperationResult.Fail("INVALID_DOWNLOADS_DIR", "Downloads directory cannot be empty.");
        return OperationResult.Ok();
    }

    public const int MaxRecentProjects = 10;

    public OperationResult AddRecentProject(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath) || projectPath.Contains('\0'))
            return OperationResult.Fail("PROJ_INVALID_PATH", "Project path cannot be empty.");

        lock (_gate)
        {
            var full = Path.GetFullPath(projectPath.Trim());
            var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var list = NormalizeRecentProjects(Current.RecentProjects);
            list.RemoveAll(p => string.Equals(p, full, cmp));
            list.Insert(0, full);
            if (list.Count > MaxRecentProjects)
                list.RemoveRange(MaxRecentProjects, list.Count - MaxRecentProjects);
            Current.RecentProjects = list;
            return Save(Current);
        }
    }

    public OperationResult RemoveRecentProject(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
            return OperationResult.Ok();

        lock (_gate)
        {
            var full = Path.GetFullPath(projectPath.Trim());
            var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var list = NormalizeRecentProjects(Current.RecentProjects);
            list.RemoveAll(p => string.Equals(p, full, cmp) || string.Equals(p, projectPath.Trim(), cmp));
            Current.RecentProjects = list;
            return Save(Current);
        }
    }

    public OperationResult ClearRecentProjects()
    {
        lock (_gate)
        {
            Current.RecentProjects = new List<string>();
            return Save(Current);
        }
    }

    private static List<string> NormalizeRecentProjects(IEnumerable<string>? paths)
    {
        var result = new List<string>();
        if (paths is null) return result;
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.Contains('\0')) continue;
            if (!raw.Trim().EndsWith(AppMetadata.ProjectFileExtension, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var full = Path.GetFullPath(raw.Trim());
                if (seen.Add(full))
                    result.Add(full);
            }
            catch { /* skip invalid entry */ }
            if (result.Count >= MaxRecentProjects) break;
        }
        return result;
    }

    private static void Migrate(AppSettings settings)
    {
        if (settings.SchemaVersion < AppMetadata.ConfigSchemaVersion)
        {
            settings.SchemaVersion = AppMetadata.ConfigSchemaVersion;
        }
        settings.RecentProjects = NormalizeRecentProjects(settings.RecentProjects);
    }

    private AppSettings Normalize(AppSettings s)
    {
        var d = CreateDefaults(Path.GetDirectoryName(_configPath)!);
        return new AppSettings
        {
            SchemaVersion = AppMetadata.ConfigSchemaVersion,
            Theme = s.Theme,
            CustomAdbPath = s.CustomAdbPath ?? string.Empty,
            CommandTimeoutSeconds = Math.Clamp(s.CommandTimeoutSeconds, 5, 300),
            ApkInstallTimeoutSeconds = Math.Clamp(s.ApkInstallTimeoutSeconds, 15, 600),
            SerialBaudRate = s.SerialBaudRate is 9600 or 19200 or 38400 or 57600 or 115200 or 230400 or 460800 or 921600 ? s.SerialBaudRate : 115200,
            DownloadsDirectory = string.IsNullOrWhiteSpace(s.DownloadsDirectory) ? d.DownloadsDirectory : s.DownloadsDirectory,
            ExplicitTestModeEnabled = s.ExplicitTestModeEnabled,
            MaxHistoryEntries = Math.Clamp(s.MaxHistoryEntries, 10, 10000),
            UiFontSize = Math.Clamp(s.UiFontSize, 10.0, 20.0),
            RecentProjects = NormalizeRecentProjects(s.RecentProjects),
            LastUpdatedUtc = DateTimeOffset.UtcNow
        };
    }

    private static void QuarantineCorruptFile(string path)
    {
        try
        {
            var dest = $"{path}.corrupt.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
            File.Move(path, dest, overwrite: true);
        }
        catch { /* ignore */ }
    }
}
