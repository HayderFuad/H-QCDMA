using System.Text.Json;
using System.Text.RegularExpressions;
using HQcdma.Core;
using HQcdma.Security;

namespace HQcdma.Protocols;

public interface IProtocolModule
{
    string Name { get; }
    string Version { get; }
    bool IsVerifiedProtocol { get; }
}

/// <summary>
/// Parses verified Android Debug Bridge (ADB) text outputs (devices -l, getprop, get-state, install).
/// Uses anchored line matching and strict null guards so filenames or messages never trigger false positives.
/// </summary>
public sealed partial class AdbProtocolParser : IProtocolModule
{
    public string Name => "ADB Text Protocol";
    public string Version => "1.1";
    public bool IsVerifiedProtocol => true;

    [GeneratedRegex(@"^\[(?<k>[^\]]+)\]:\s*\[(?<v>.*)\]$", RegexOptions.Compiled)]
    private static partial Regex GetPropLineRegex();

    [GeneratedRegex(@"^Success\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex InstallSuccessLineRegex();

    [GeneratedRegex(@"^Failure(?:\s*\[(?<code>[^\]]+)\])?(?::\s*(?<detail>.*))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex InstallFailureLineRegex();

    [GeneratedRegex(@"^(?:adb:\s*)?error:\s*(?<msg>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AdbErrorLineRegex();

    public IReadOnlyList<DeviceInfo> ParseDevicesOutput(string? stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
            return Array.Empty<DeviceInfo>();

        var result = new List<DeviceInfo>();
        var lines = stdout.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var afterHeader = false;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.StartsWith("List of devices attached", StringComparison.OrdinalIgnoreCase))
            {
                afterHeader = true;
                continue;
            }
            if (line.StartsWith('*')) // * daemon started successfully
                continue;
            if (!afterHeader && !line.Contains('\t'))
                continue;

            var parts = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                continue;

            var serial = parts[0];
            string stateText = parts[1].ToLowerInvariant();
            int propStartIndex = 2;

            // Handle multi-word state "no permissions"
            if (stateText == "no" && parts.Length >= 3 && parts[2].Equals("permissions", StringComparison.OrdinalIgnoreCase))
            {
                stateText = "no permissions";
                propStartIndex = 3;
            }

            var state = MapAdbState(stateText);

            string? model = null;
            string? product = null;
            var extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["adbState"] = stateText
            };
            for (int i = propStartIndex; i < parts.Length; i++)
            {
                var kv = parts[i].Split(':', 2);
                if (kv.Length == 2)
                {
                    extra[kv[0]] = kv[1];
                    if (kv[0].Equals("model", StringComparison.OrdinalIgnoreCase))
                        model = kv[1].Replace('_', ' ');
                    else if (kv[0].Equals("product", StringComparison.OrdinalIgnoreCase))
                        product = kv[1];
                }
            }

            result.Add(new DeviceInfo(
                Id: serial,
                DisplayName: model ?? serial,
                Transport: DeviceTransportKind.Adb,
                State: state,
                Model: model,
                Product: product,
                PortOrEndpoint: $"adb://{serial}",
                IsSimulatedTestDevice: false,
                AdditionalProperties: extra));
        }

        return result;
    }

    public static DeviceConnectionState MapAdbState(string? stateText)
    {
        if (string.IsNullOrWhiteSpace(stateText))
            return DeviceConnectionState.Disconnected;

        return stateText.Trim().ToLowerInvariant() switch
        {
            "device" => DeviceConnectionState.Connected,
            "unauthorized" => DeviceConnectionState.Unauthorized,
            "authorizing" => DeviceConnectionState.Authorizing,
            "offline" => DeviceConnectionState.Offline,
            "recovery" => DeviceConnectionState.Recovery,
            "sideload" => DeviceConnectionState.Sideload,
            "bootloader" => DeviceConnectionState.Bootloader,
            "rescue" => DeviceConnectionState.Rescue,
            "connecting" => DeviceConnectionState.Connecting,
            "no permissions" => DeviceConnectionState.NoPermissions,
            _ => DeviceConnectionState.Error
        };
    }

    public IReadOnlyDictionary<string, string> ParseGetPropOutput(string? stdout)
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(stdout))
            return props;

        foreach (var raw in stdout.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var m = GetPropLineRegex().Match(raw.Trim());
            if (m.Success)
                props[m.Groups["k"].Value] = m.Groups["v"].Value;
        }
        return props;
    }

    public OperationResult<string> ParseInstallResult(int exitCode, string? stdout, string? stderr)
    {
        var safeOut = stdout ?? string.Empty;
        var safeErr = stderr ?? string.Empty;
        var lines = $"{safeOut}\n{safeErr}"
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToArray();
        var combined = string.Join("\n", lines);

        string? failureCode = null;
        string? errorMessage = null;
        bool hasSuccessLine = false;

        foreach (var line in lines)
        {
            var failMatch = InstallFailureLineRegex().Match(line);
            if (failMatch.Success)
            {
                failureCode = failMatch.Groups["code"].Success ? failMatch.Groups["code"].Value.Trim() : "FAILURE";
                errorMessage = line;
                break;
            }

            var errMatch = AdbErrorLineRegex().Match(line);
            if (errMatch.Success)
            {
                errorMessage = errMatch.Groups["msg"].Value.Trim();
                break;
            }

            if (InstallSuccessLineRegex().IsMatch(line))
                hasSuccessLine = true;
        }

        // Require exitCode==0, NO Failure/error lines, and an exact anchored "Success" line.
        if (exitCode == 0 && failureCode is null && errorMessage is null && hasSuccessLine)
            return OperationResult<string>.Ok("Application installed successfully.");

        if (!string.IsNullOrWhiteSpace(failureCode))
        {
            if (failureCode.Equals("INSTALL_FAILED_INSUFFICIENT_STORAGE", StringComparison.OrdinalIgnoreCase))
                return OperationResult<string>.Fail("INSUFFICIENT_STORAGE", "Not enough storage on device to install APK.", combined);
            if (failureCode.Equals("INSTALL_FAILED_VERSION_DOWNGRADE", StringComparison.OrdinalIgnoreCase))
                return OperationResult<string>.Fail("VERSION_DOWNGRADE", "Device already has a newer version installed.", combined);
            if (failureCode.Equals("INSTALL_FAILED_UPDATE_INCOMPATIBLE", StringComparison.OrdinalIgnoreCase))
                return OperationResult<string>.Fail("SIGNATURE_MISMATCH", "Installed app signature does not match the APK.", combined);
            return OperationResult<string>.Fail("INSTALL_FAILED", $"Application installation failed ({failureCode}).", combined);
        }

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            var errLower = errorMessage.ToLowerInvariant();
            if (errLower.Contains("more than one device"))
                return OperationResult<string>.Fail("MULTIPLE_DEVICES", "Multiple ADB devices detected. Specify a single target device.", combined);
            if (errLower.Contains("no devices") || errLower.Contains("not found"))
                return OperationResult<string>.Fail("NO_DEVICE", "No authorized ADB device is connected.", combined);
            if (errLower.Contains("device unauthorized") || errLower.Contains("unauthorized."))
                return OperationResult<string>.Fail("DEVICE_UNAUTHORIZED", "Authorize USB debugging on the device and retry.", combined);
            if (errLower.Contains("device offline"))
                return OperationResult<string>.Fail("DEVICE_OFFLINE", "Target device is offline. Reconnect USB cable and retry.", combined);
            if (errLower.Contains("insufficient permissions") || errLower.Contains("no permissions"))
                return OperationResult<string>.Fail("NO_PERMISSIONS", "Insufficient USB permissions to access device.", combined);
        }

        return OperationResult<string>.Fail(
            "INSTALL_FAILED",
            "Application installation failed.",
            string.IsNullOrWhiteSpace(combined) ? $"Exit code {exitCode}" : combined);
    }

    public OperationResult<string> ParseAdbVersion(int exitCode, string? stdout, string? stderr)
    {
        var safeOut = stdout ?? string.Empty;
        var safeErr = stderr ?? string.Empty;
        if (exitCode != 0)
            return OperationResult<string>.Fail("ADB_VERSION_FAILED", "Failed to query ADB version.", safeErr);
        if (string.IsNullOrWhiteSpace(safeOut))
            return OperationResult<string>.Fail("ADB_VERSION_EMPTY", "ADB returned empty version output.");

        var firstLine = safeOut.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .FirstOrDefault() ?? safeOut.Trim();
        return OperationResult<string>.Ok(firstLine);
    }

    public DeviceConnectionState ParseGetStateOutput(int exitCode, string? stdout, string? stderr)
    {
        var safeOut = stdout ?? string.Empty;
        var safeErr = stderr ?? string.Empty;

        if (exitCode != 0)
        {
            var err = safeErr.ToLowerInvariant();
            if (err.Contains("device unauthorized") || err.Contains("error: unauthorized"))
                return DeviceConnectionState.Unauthorized;
            if (err.Contains("authorizing"))
                return DeviceConnectionState.Authorizing;
            if (err.Contains("device offline") || err.Contains("error: offline"))
                return DeviceConnectionState.Offline;
            if (err.Contains("no permissions") || err.Contains("insufficient permissions"))
                return DeviceConnectionState.NoPermissions;
            if (err.Contains("more than one device"))
                return DeviceConnectionState.Error;
            return DeviceConnectionState.Disconnected;
        }

        return MapAdbState(safeOut);
    }
}

public sealed record MaintenanceFileReport(string FilePath, long SizeBytes, string Sha256, bool Removed, string Reason, bool VerifiedAgainstManifest = false);

public sealed record MaintenanceSummary(
    int Checked,
    int Verified,
    int Removed,
    long BytesReclaimed,
    IReadOnlyList<MaintenanceFileReport> Items,
    int Hashed = 0,
    int SkippedErrors = 0,
    int SkippedActive = 0);

/// <summary>
/// Implements downloads directory maintenance: separates Hashed (SHA-256 computed) from Verified
/// (matched against an expected manifest digest), skips hashing stale temp files, guards active files,
/// isolates per-file I/O errors, and supports optional recursive scanning.
/// </summary>
public sealed class DownloadsMaintenanceWorkflow
{
    public async Task<OperationResult<MaintenanceSummary>> RunAsync(
        string directoryPath,
        IReadOnlyDictionary<string, string>? expectedSha256ByFileName,
        bool removeCorruptOrEmpty,
        CancellationToken ct = default,
        bool recursive = false,
        TimeSpan? minTempAgeToDelete = null)
    {
        var dirCheck = InputValidator.ValidateDirectoryPath(directoryPath);
        if (!dirCheck.IsSuccess)
            return OperationResult<MaintenanceSummary>.Fail(dirCheck.Error!.Code, dirCheck.Error.Message);

        var root = dirCheck.Value!;
        if (!Directory.Exists(root))
            return OperationResult<MaintenanceSummary>.Ok(new MaintenanceSummary(0, 0, 0, 0, Array.Empty<MaintenanceFileReport>(), 0, 0, 0));

        int checkedCount = 0, verifiedCount = 0, hashedCount = 0, removedCount = 0, skippedErrors = 0, skippedActive = 0;
        long reclaimed = 0;
        var items = new List<MaintenanceFileReport>();
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(root, "*", searchOption);
        }
        catch (Exception ex)
        {
            return OperationResult<MaintenanceSummary>.Fail("MAINT_ENUM_FAILED", "Failed to enumerate directory contents.", ex.Message, ex);
        }

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            checkedCount++;

            string sha = string.Empty;
            string reason;
            bool isBad = false;
            bool isActive = false;
            bool verifiedAgainstManifest = false;
            long length = 0;

            try
            {
                var fi = new FileInfo(file);
                length = fi.Length;
                var isTempFile = fi.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                    || fi.Name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase);

                if (length == 0)
                {
                    if (IsFileLocked(file))
                    {
                        isActive = true;
                        skippedActive++;
                        reason = "Empty file is currently in use (preserved)";
                    }
                    else
                    {
                        isBad = true;
                        reason = "Empty file (0 bytes)";
                    }
                }
                else if (isTempFile)
                {
                    // Avoid hashing stale temp files slated for removal, and preserve active/recent downloads.
                    var age = DateTime.UtcNow - fi.LastWriteTimeUtc;
                    if (IsFileLocked(file) || (minTempAgeToDelete.HasValue && age < minTempAgeToDelete.Value))
                    {
                        isActive = true;
                        skippedActive++;
                        reason = "Recent or active temporary download (preserved)";
                    }
                    else
                    {
                        isBad = true;
                        reason = "Stale temporary download file (skipped hashing)";
                    }
                }
                else
                {
                    sha = await IntegrityService.ComputeFileSha256HexAsync(file, ct).ConfigureAwait(false);
                    hashedCount++;
                    if (expectedSha256ByFileName is not null && expectedSha256ByFileName.TryGetValue(fi.Name, out var expected))
                    {
                        if (IntegrityService.FixedTimeHexEquals(expected, sha))
                        {
                            verifiedCount++;
                            verifiedAgainstManifest = true;
                            reason = "SHA-256 verified against manifest";
                        }
                        else
                        {
                            isBad = true;
                            reason = "SHA-256 mismatch against manifest";
                        }
                    }
                    else
                    {
                        reason = "Hashed only (no expected SHA-256 manifest provided)";
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                skippedErrors++;
                items.Add(new MaintenanceFileReport(file, length, sha, false, $"Skipped due to I/O error: {ex.Message}", false));
                continue;
            }

            bool removed = false;
            if (isBad && !isActive && removeCorruptOrEmpty)
            {
                try
                {
                    File.Delete(file);
                    removed = true;
                    removedCount++;
                    reclaimed += length;
                }
                catch (Exception ex)
                {
                    skippedErrors++;
                    reason += $" (delete failed: {ex.Message})";
                }
            }

            items.Add(new MaintenanceFileReport(file, length, sha, removed, reason, verifiedAgainstManifest));
        }

        return OperationResult<MaintenanceSummary>.Ok(new MaintenanceSummary(
            checkedCount, verifiedCount, removedCount, reclaimed, items, hashedCount, skippedErrors, skippedActive));
    }

    private static bool IsFileLocked(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public sealed record HqProjectDocument(
    int FormatVersion,
    string Name,
    string CreatedBy,
    DateTimeOffset SavedAtUtc,
    string? Notes,
    IReadOnlyList<string> ReferencedPaths,
    string? SelectedTab = null,
    string? TargetPort = null,
    int? BaudRate = null);

public static class ProjectFileFormat
{
    public const int CurrentFormatVersion = 1;
    public const long MaxProjectFileBytes = 5L * 1024 * 1024;
    public const int MaxProjectNameLength = 128;
    public const int MaxNotesLength = 64 * 1024;
    public const int MaxReferencedPaths = 200;

    private static readonly int[] SupportedBaudRates = { 9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600 };

    public static readonly string[] ValidTabs = { "CDMA", "3G4G", "SAMSUNG", "LG", "ADB", "Settings", "Info" };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 16
    };

    public static HqProjectDocument CreateNew(
        string name,
        string? notes = null,
        IReadOnlyList<string>? referencedPaths = null,
        string? selectedTab = "CDMA",
        string? targetPort = null,
        int? baudRate = null,
        string? createdBy = null)
    {
        var user = string.IsNullOrWhiteSpace(createdBy)
            ? (string.IsNullOrWhiteSpace(Environment.UserName) ? "User" : Environment.UserName)
            : createdBy.Trim();

        return new HqProjectDocument(
            CurrentFormatVersion,
            string.IsNullOrWhiteSpace(name) ? "Untitled Project" : name.Trim(),
            user,
            DateTimeOffset.UtcNow,
            notes,
            referencedPaths ?? Array.Empty<string>(),
            string.IsNullOrWhiteSpace(selectedTab) ? "CDMA" : NormalizeTab(selectedTab) ?? "CDMA",
            targetPort,
            baudRate);
    }

    public static string? NormalizeTab(string? tab)
    {
        if (string.IsNullOrWhiteSpace(tab)) return null;
        return ValidTabs.FirstOrDefault(t => t.Equals(tab.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static OperationResult<string> ValidatePath(string? path, bool mustExist)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\0'))
            return OperationResult<string>.Fail("PROJ_INVALID_PATH", "Project file path cannot be empty or contain null characters.");

        string full;
        try
        {
            full = Path.GetFullPath(path.Trim());
        }
        catch (Exception ex)
        {
            return OperationResult<string>.Fail("PROJ_INVALID_PATH", "Project file path is invalid.", ex.Message, ex);
        }

        if (!string.Equals(Path.GetExtension(full), AppMetadata.ProjectFileExtension, StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("PROJ_EXTENSION", $"Project file must use the {AppMetadata.ProjectFileExtension} extension.");

        if (Directory.Exists(full))
            return OperationResult<string>.Fail("PROJ_IS_DIRECTORY", "Selected project path is a directory, not a file.");

        if (mustExist && !File.Exists(full))
            return OperationResult<string>.Fail("PROJ_NOT_FOUND", "Project file not found or inaccessible.");

        return OperationResult<string>.Ok(full);
    }

    public static OperationResult<HqProjectDocument> ValidateAndNormalize(HqProjectDocument? doc)
    {
        if (doc is null)
            return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID", "Project document is empty or invalid.");

        if (doc.FormatVersion < 1)
            return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID_VERSION", $"Invalid or unsupported project format version: {doc.FormatVersion}. Version must be >= 1.");

        if (doc.FormatVersion > CurrentFormatVersion)
            return OperationResult<HqProjectDocument>.Fail(
                "PROJ_UNSUPPORTED_VERSION",
                $"Project format version {doc.FormatVersion} is newer than supported version {CurrentFormatVersion}. Update H-QCDMA to open this file.");

        if (string.IsNullOrWhiteSpace(doc.Name))
            return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID_NAME", "Project name cannot be empty.");

        var trimmedName = doc.Name.Trim();
        if (trimmedName.Length > MaxProjectNameLength || trimmedName.Any(char.IsControl))
            return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID_NAME", $"Project name must be 1–{MaxProjectNameLength} printable characters.");

        if (doc.Notes is not null && doc.Notes.Length > MaxNotesLength)
            return OperationResult<HqProjectDocument>.Fail("PROJ_NOTES_TOO_LARGE", $"Project notes exceed {MaxNotesLength} characters.");

        string? normalizedTab = null;
        if (!string.IsNullOrWhiteSpace(doc.SelectedTab))
        {
            normalizedTab = NormalizeTab(doc.SelectedTab);
            if (normalizedTab is null)
                return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID_TAB", $"Invalid SelectedTab '{doc.SelectedTab}'. Expected one of: {string.Join(", ", ValidTabs)}.");
        }

        if (doc.BaudRate.HasValue && Array.IndexOf(SupportedBaudRates, doc.BaudRate.Value) < 0)
            return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID_BAUD", $"Unsupported BaudRate in project file: {doc.BaudRate.Value}.");

        var refs = doc.ReferencedPaths ?? Array.Empty<string>();
        if (refs.Count > MaxReferencedPaths)
            return OperationResult<HqProjectDocument>.Fail("PROJ_TOO_MANY_REFS", $"Project references exceed the maximum allowed limit ({MaxReferencedPaths}).");

        var invalidChars = Path.GetInvalidPathChars();
        var cleanRefs = new List<string>(refs.Count);
        foreach (var r in refs)
        {
            if (r is null) continue;
            var t = r.Trim();
            if (t.Length == 0) continue;
            if (t.Contains('\0') || t.Any(char.IsControl) || t.IndexOfAny(invalidChars) >= 0 || t.Length > 4096)
                return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID_REF", $"Project contains an invalid referenced path: {t}");
            cleanRefs.Add(t);
        }

        var normalized = doc with
        {
            FormatVersion = doc.FormatVersion,
            Name = trimmedName,
            CreatedBy = string.IsNullOrWhiteSpace(doc.CreatedBy) ? "Unknown" : doc.CreatedBy.Trim(),
            SavedAtUtc = doc.SavedAtUtc == default ? DateTimeOffset.UtcNow : doc.SavedAtUtc,
            ReferencedPaths = cleanRefs,
            SelectedTab = normalizedTab
        };

        return OperationResult<HqProjectDocument>.Ok(normalized);
    }

    public static void Save(string path, HqProjectDocument doc)
    {
        var res = SaveSafe(path, doc);
        if (!res.IsSuccess)
            throw new IOException($"{res.Error!.Code}: {res.Error.Message}", res.Error.Exception);
    }

    public static OperationResult<string> SaveSafe(string path, HqProjectDocument doc)
    {
        var pathCheck = ValidatePath(path, mustExist: false);
        if (!pathCheck.IsSuccess)
            return OperationResult<string>.Fail(pathCheck.Error!.Code, pathCheck.Error.Message, pathCheck.Error.Detail, pathCheck.Error.Exception);

        var docCheck = ValidateAndNormalize(doc with { SavedAtUtc = DateTimeOffset.UtcNow });
        if (!docCheck.IsSuccess)
            return OperationResult<string>.Fail(docCheck.Error!.Code, docCheck.Error.Message);

        try
        {
            var json = JsonSerializer.Serialize(docCheck.Value!, WriteOptions);
            PathSafety.AtomicWriteAllText(pathCheck.Value!, json);
            return OperationResult<string>.Ok(pathCheck.Value!);
        }
        catch (Exception ex)
        {
            return OperationResult<string>.Fail("PROJ_SAVE_FAILED", $"Failed to save project file: {ex.Message}", ex.Message, ex);
        }
    }

    public static OperationResult<HqProjectDocument> Load(string path)
    {
        var pathCheck = ValidatePath(path, mustExist: true);
        if (!pathCheck.IsSuccess)
            return OperationResult<HqProjectDocument>.Fail(pathCheck.Error!.Code, pathCheck.Error.Message, pathCheck.Error.Detail, pathCheck.Error.Exception);

        var fullPath = pathCheck.Value!;
        try
        {
            var fi = new FileInfo(fullPath);
            if (fi.Length == 0)
                return OperationResult<HqProjectDocument>.Fail("PROJ_EMPTY", "Project file is empty.");
            if (fi.Length > MaxProjectFileBytes)
                return OperationResult<HqProjectDocument>.Fail("PROJ_TOO_LARGE", $"Project file exceeds maximum safe size ({MaxProjectFileBytes / (1024 * 1024)} MB).");

            var raw = File.ReadAllText(fullPath);
            if (string.IsNullOrWhiteSpace(raw) || raw.Contains('\0'))
                return OperationResult<HqProjectDocument>.Fail("PROJ_CORRUPT", "Project file is corrupt or not valid UTF-8 JSON.");

            using var jsonDoc = JsonDocument.Parse(raw, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 16
            });
            if (jsonDoc.RootElement.ValueKind != JsonValueKind.Object)
                return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID", "Project file root must be a JSON object.");

            var root = jsonDoc.RootElement;
            bool hasName = root.TryGetProperty("name", out _) || root.TryGetProperty("Name", out _);
            if (!hasName)
                return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID", "Project file is missing required 'name' field.");

            var doc = JsonSerializer.Deserialize<HqProjectDocument>(raw, ReadOptions);
            if (doc is null)
                return OperationResult<HqProjectDocument>.Fail("PROJ_INVALID", "Project file deserialized to null.");

            return ValidateAndNormalize(doc);
        }
        catch (JsonException ex)
        {
            return OperationResult<HqProjectDocument>.Fail("PROJ_CORRUPT", "Project file contains malformed JSON.", ex.Message, ex);
        }
        catch (Exception ex)
        {
            return OperationResult<HqProjectDocument>.Fail("PROJ_READ_ERROR", "Failed to read project file.", ex.Message, ex);
        }
    }
}
