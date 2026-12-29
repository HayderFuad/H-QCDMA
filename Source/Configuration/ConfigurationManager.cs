using System.Text;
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

    public AppSettings Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Theme = Theme,
        CustomAdbPath = CustomAdbPath ?? string.Empty,
        CommandTimeoutSeconds = CommandTimeoutSeconds,
        ApkInstallTimeoutSeconds = ApkInstallTimeoutSeconds,
        SerialBaudRate = SerialBaudRate,
        DownloadsDirectory = DownloadsDirectory ?? string.Empty,
        ExplicitTestModeEnabled = ExplicitTestModeEnabled,
        MaxHistoryEntries = MaxHistoryEntries,
        UiFontSize = UiFontSize,
        RecentProjects = RecentProjects is null ? new List<string>() : new List<string>(RecentProjects),
        LastUpdatedUtc = LastUpdatedUtc
    };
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

    public const int MaxRecentProjects = 10;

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
        RecentProjects = new List<string>(),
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
                    ? OperationResult<AppSettings>.Ok(Current.Clone())
                    : OperationResult<AppSettings>.Fail(saveRes.Error!.Code, saveRes.Error.Message);
            }

            try
            {
                var json = File.ReadAllText(_configPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is null)
                    throw new InvalidDataException("Configuration JSON deserialized to null.");

                bool modified = Migrate(loaded);
                var validation = Validate(loaded);
                if (!validation.IsSuccess)
                {
                    _logger.Warn("Config", "Invalid settings detected; normalizing and persisting defaults.", validation.Error!.Message);
                    loaded = Normalize(loaded);
                    modified = true;
                }

                if (modified)
                {
                    var saveNorm = Save(loaded);
                    if (!saveNorm.IsSuccess)
                    {
                        Current = loaded;
                        _logger.Warn("Config", "Normalized settings applied in memory, but failed to persist to disk.", saveNorm.Error?.Message);
                    }
                }
                else
                {
                    Current = loaded;
                }

                _logger.Info("Config", "Configuration loaded.", _configPath);
                return OperationResult<AppSettings>.Ok(Current.Clone());
            }
            catch (Exception ex)
            {
                QuarantineCorruptFile(_configPath, _logger);
                var defaults = CreateDefaults(Path.GetDirectoryName(_configPath)!);
                Save(defaults);
                _logger.Error("Config", "Corrupt configuration quarantined and reset to defaults.", ex.Message);
                return OperationResult<AppSettings>.Fail("CONFIG_CORRUPT_RESET", "Configuration file was corrupt and reset to safe defaults.", ex.Message, ex);
            }
        }
    }

    public OperationResult Save(AppSettings settings)
    {
        if (settings is null)
            return OperationResult.Fail("CONFIG_NULL", "Settings cannot be null.");

        lock (_gate)
        {
            var validation = Validate(settings);
            if (!validation.IsSuccess)
                return validation;

            var dirCheck = InputValidator.ValidateDirectoryPath(settings.DownloadsDirectory);
            if (!dirCheck.IsSuccess)
                return OperationResult.Fail("INVALID_DOWNLOADS_DIR", dirCheck.Error!.Message);

            // Clone before mutating metadata so failed saves never mutate the caller's object.
            var snapshot = settings.Clone();
            snapshot.SchemaVersion = AppMetadata.ConfigSchemaVersion;
            snapshot.DownloadsDirectory = dirCheck.Value!;
            snapshot.CustomAdbPath = (snapshot.CustomAdbPath ?? string.Empty).Trim();
            snapshot.RecentProjects = NormalizeRecentProjects(snapshot.RecentProjects);
            snapshot.LastUpdatedUtc = DateTimeOffset.UtcNow;

            try
            {
                Directory.CreateDirectory(snapshot.DownloadsDirectory);
                var json = JsonSerializer.Serialize(snapshot, JsonOptions);
                PathSafety.AtomicWriteAllText(_configPath, json);
                Current = snapshot;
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
        if (string.IsNullOrWhiteSpace(backupFilePath) || backupFilePath.Contains('\0'))
            return OperationResult<string>.Fail("CONFIG_BACKUP_INVALID_PATH", "Backup file path is invalid.");

        lock (_gate)
        {
            try
            {
                var rawSettingsJson = JsonSerializer.Serialize(Current, JsonOptions);
                var sha = IntegrityService.ComputeStringSha256Hex(rawSettingsJson);
                var createdUtc = DateTimeOffset.UtcNow;

                using var ms = new MemoryStream();
                using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("SchemaVersion", AppMetadata.ConfigSchemaVersion);
                    writer.WriteString("Sha256", sha);
                    writer.WriteString("CreatedAtUtc", createdUtc);
                    writer.WritePropertyName("Settings");
                    writer.WriteRawValue(rawSettingsJson);
                    writer.WriteEndObject();
                }

                PathSafety.AtomicWriteAllText(backupFilePath, Encoding.UTF8.GetString(ms.ToArray()));
                _logger.Info("Config", "Configuration backup created.", backupFilePath);
                return OperationResult<string>.Ok(sha);
            }
            catch (Exception ex)
            {
                return OperationResult<string>.Fail("CONFIG_BACKUP_FAILED", "Failed to create configuration backup.", ex.Message, ex);
            }
        }
    }

    public OperationResult RestoreBackup(string backupFilePath)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || backupFilePath.Contains('\0'))
            return OperationResult.Fail("BACKUP_INVALID_PATH", "Backup file path is invalid.");

        lock (_gate)
        {
            if (!File.Exists(backupFilePath))
                return OperationResult.Fail("BACKUP_NOT_FOUND", "Backup file not found.");

            try
            {
                var json = File.ReadAllText(backupFilePath);
                using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = 32
                });
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return OperationResult.Fail("BACKUP_INVALID", "Backup file format is invalid.");

                if (!root.TryGetProperty("Sha256", out var shaEl) || shaEl.ValueKind != JsonValueKind.String)
                    return OperationResult.Fail("BACKUP_INVALID", "Backup file is missing Sha256 hash.");

                if (!root.TryGetProperty("Settings", out var settingsEl) || settingsEl.ValueKind != JsonValueKind.Object)
                    return OperationResult.Fail("BACKUP_INVALID", "Backup file is missing Settings payload.");

                var expectedSha = shaEl.GetString() ?? string.Empty;
                var rawSettings = settingsEl.GetRawText();
                bool hashOk = IntegrityService.FixedTimeHexEquals(expectedSha, IntegrityService.ComputeStringSha256Hex(rawSettings));
                if (!hashOk)
                {
                    // Fallback check for whitespace-only formatting differences in legacy v1.0.0 indented backups.
                    var normalized = JsonSerializer.Serialize(settingsEl, JsonOptions);
                    hashOk = IntegrityService.FixedTimeHexEquals(expectedSha, IntegrityService.ComputeStringSha256Hex(normalized));
                }

                if (!hashOk)
                    return OperationResult.Fail("BACKUP_HASH_MISMATCH", "Backup integrity check (SHA-256) failed.");

                var restored = settingsEl.Deserialize<AppSettings>(JsonOptions);
                if (restored is null)
                    return OperationResult.Fail("BACKUP_INVALID", "Backup settings deserialized to null.");

                Migrate(restored);
                return Save(restored);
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
        var dirCheck = InputValidator.ValidateDirectoryPath(s.DownloadsDirectory);
        if (!dirCheck.IsSuccess)
            return OperationResult.Fail("INVALID_DOWNLOADS_DIR", "Downloads directory cannot be empty or invalid.");
        return OperationResult.Ok();
    }

    public OperationResult AddRecentProject(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath) || projectPath.Contains('\0'))
            return OperationResult.Fail("PROJ_INVALID_PATH", "Project path cannot be empty.");

        string full;
        try
        {
            full = Path.GetFullPath(projectPath.Trim());
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("PROJ_INVALID_PATH", "Project path is invalid.", ex.Message, ex);
        }

        if (!string.Equals(Path.GetExtension(full), AppMetadata.ProjectFileExtension, StringComparison.OrdinalIgnoreCase))
            return OperationResult.Fail("PROJ_EXTENSION", $"Only {AppMetadata.ProjectFileExtension} files can be added to Recent Projects.");

        lock (_gate)
        {
            var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var list = NormalizeRecentProjects(Current.RecentProjects);
            list.RemoveAll(p => string.Equals(p, full, cmp));
            list.Insert(0, full);
            if (list.Count > MaxRecentProjects)
                list.RemoveRange(MaxRecentProjects, list.Count - MaxRecentProjects);

            var candidate = Current.Clone();
            candidate.RecentProjects = list;
            return Save(candidate);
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

            var candidate = Current.Clone();
            candidate.RecentProjects = list;
            return Save(candidate);
        }
    }

    public OperationResult ClearRecentProjects()
    {
        lock (_gate)
        {
            var candidate = Current.Clone();
            candidate.RecentProjects = new List<string>();
            return Save(candidate);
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

    private static bool Migrate(AppSettings settings)
    {
        bool changed = false;
        if (settings.SchemaVersion < AppMetadata.ConfigSchemaVersion)
        {
            settings.SchemaVersion = AppMetadata.ConfigSchemaVersion;
            changed = true;
        }
        var normRecent = NormalizeRecentProjects(settings.RecentProjects);
        if (settings.RecentProjects is null || normRecent.Count != settings.RecentProjects.Count)
        {
            settings.RecentProjects = normRecent;
            changed = true;
        }
        return changed;
    }

    private AppSettings Normalize(AppSettings s)
    {
        var d = CreateDefaults(Path.GetDirectoryName(_configPath)!);
        var dirCheck = InputValidator.ValidateDirectoryPath(s.DownloadsDirectory);
        return new AppSettings
        {
            SchemaVersion = AppMetadata.ConfigSchemaVersion,
            Theme = s.Theme,
            CustomAdbPath = s.CustomAdbPath ?? string.Empty,
            CommandTimeoutSeconds = Math.Clamp(s.CommandTimeoutSeconds, 5, 300),
            ApkInstallTimeoutSeconds = Math.Clamp(s.ApkInstallTimeoutSeconds, 15, 600),
            SerialBaudRate = s.SerialBaudRate is 9600 or 19200 or 38400 or 57600 or 115200 or 230400 or 460800 or 921600 ? s.SerialBaudRate : 115200,
            DownloadsDirectory = dirCheck.IsSuccess ? dirCheck.Value! : d.DownloadsDirectory,
            ExplicitTestModeEnabled = s.ExplicitTestModeEnabled,
            MaxHistoryEntries = Math.Clamp(s.MaxHistoryEntries, 10, 10000),
            UiFontSize = Math.Clamp(s.UiFontSize, 10.0, 20.0),
            RecentProjects = NormalizeRecentProjects(s.RecentProjects),
            LastUpdatedUtc = DateTimeOffset.UtcNow
        };
    }

    private static void QuarantineCorruptFile(string path, IAppLogger logger)
    {
        try
        {
            var dest = $"{path}.corrupt.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
            File.Move(path, dest, overwrite: false);
            logger.Warn("Config", $"Corrupt configuration quarantined: {Path.GetFileName(dest)}");
        }
        catch (Exception ex)
        {
            logger.Error("Config", "Failed to quarantine corrupt configuration file.", ex.Message);
        }
    }
}
