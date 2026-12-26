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
/// Parses verified Android Debug Bridge (ADB) text outputs (devices -l, getprop, install).
/// Mirrors the verified output semantics observed in QInstaller.exe without inventing undocumented commands.
/// </summary>
public sealed partial class AdbProtocolParser : IProtocolModule
{
    public string Name => "ADB Text Protocol";
    public string Version => "1.0";
    public bool IsVerifiedProtocol => true;

    [GeneratedRegex(@"^\[(?<k>[^\]]+)\]:\s*\[(?<v>.*)\]$", RegexOptions.Compiled)]
    private static partial Regex GetPropLineRegex();

    public IReadOnlyList<DeviceInfo> ParseDevicesOutput(string stdout)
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
            var stateText = parts[1].ToLowerInvariant();
            var state = stateText switch
            {
                "device" => DeviceConnectionState.Connected,
                "unauthorized" => DeviceConnectionState.Unauthorized,
                "offline" => DeviceConnectionState.Offline,
                _ => DeviceConnectionState.Error
            };

            string? model = null;
            string? product = null;
            var extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 2; i < parts.Length; i++)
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

    public IReadOnlyDictionary<string, string> ParseGetPropOutput(string stdout)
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

    public OperationResult<string> ParseInstallResult(int exitCode, string stdout, string stderr)
    {
        var combined = $"{stdout}\n{stderr}".Trim();
        if (exitCode == 0 && combined.Contains("Success", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Ok("Application installed successfully.");

        if (combined.Contains("INSTALL_FAILED_INSUFFICIENT_STORAGE", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("INSUFFICIENT_STORAGE", "Not enough storage on device to install APK.", combined);
        if (combined.Contains("INSTALL_FAILED_VERSION_DOWNGRADE", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("VERSION_DOWNGRADE", "Device already has a newer version installed.", combined);
        if (combined.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("SIGNATURE_MISMATCH", "Installed app signature does not match the APK.", combined);
        if (combined.Contains("no devices", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("NO_DEVICE", "No authorized ADB device is connected.", combined);
        if (combined.Contains("unauthorized", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("DEVICE_UNAUTHORIZED", "Authorize USB debugging on the device and retry.", combined);

        return OperationResult<string>.Fail("INSTALL_FAILED", "Application installation failed.", string.IsNullOrWhiteSpace(combined) ? $"Exit code {exitCode}" : combined);
    }

    public OperationResult<string> ParseAdbVersion(int exitCode, string stdout, string stderr)
    {
        if (exitCode != 0)
            return OperationResult<string>.Fail("ADB_VERSION_FAILED", "Failed to query ADB version.", stderr);
        if (string.IsNullOrWhiteSpace(stdout))
            return OperationResult<string>.Fail("ADB_VERSION_EMPTY", "ADB returned empty version output.");

        var firstLine = stdout.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .FirstOrDefault() ?? stdout.Trim();
        return OperationResult<string>.Ok(firstLine);
    }

    public DeviceConnectionState ParseGetStateOutput(int exitCode, string stdout, string stderr)
    {
        if (exitCode != 0)
        {
            var err = stderr.ToLowerInvariant();
            if (err.Contains("unauthorized")) return DeviceConnectionState.Unauthorized;
            if (err.Contains("offline")) return DeviceConnectionState.Offline;
            return DeviceConnectionState.Disconnected;
        }
        return stdout.Trim().ToLowerInvariant() switch
        {
            "device" => DeviceConnectionState.Connected,
            "unauthorized" => DeviceConnectionState.Unauthorized,
            "offline" => DeviceConnectionState.Offline,
            _ => DeviceConnectionState.Disconnected
        };
    }
}

public sealed record MaintenanceFileReport(string FilePath, long SizeBytes, string Sha256, bool Removed, string Reason);

public sealed record MaintenanceSummary(int Checked, int Verified, int Removed, long BytesReclaimed, IReadOnlyList<MaintenanceFileReport> Items);

/// <summary>
/// Implements verified downloads directory maintenance (SHA-256 verification and optional cleanup),
/// matching the legitimate behavior observed in QMaintenance.exe.
/// </summary>
public sealed class DownloadsMaintenanceWorkflow
{
    public async Task<OperationResult<MaintenanceSummary>> RunAsync(
        string directoryPath,
        IReadOnlyDictionary<string, string>? expectedSha256ByFileName,
        bool removeCorruptOrEmpty,
        CancellationToken ct = default)
    {
        var dirCheck = InputValidator.ValidateDirectoryPath(directoryPath);
        if (!dirCheck.IsSuccess)
            return OperationResult<MaintenanceSummary>.Fail(dirCheck.Error!.Code, dirCheck.Error.Message);

        var root = dirCheck.Value!;
        if (!Directory.Exists(root))
            return OperationResult<MaintenanceSummary>.Ok(new MaintenanceSummary(0, 0, 0, 0, Array.Empty<MaintenanceFileReport>()));

        int checkedCount = 0, verifiedCount = 0, removedCount = 0;
        long reclaimed = 0;
        var items = new List<MaintenanceFileReport>();

        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly))
        {
            ct.ThrowIfCancellationRequested();
            var fi = new FileInfo(file);
            checkedCount++;

            string sha = string.Empty;
            string reason;
            bool isBad = false;

            if (fi.Length == 0)
            {
                isBad = true;
                reason = "Empty file (0 bytes)";
            }
            else if (fi.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || fi.Name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase))
            {
                isBad = true;
                reason = "Stale temporary download file";
                sha = await IntegrityService.ComputeFileSha256HexAsync(file, ct).ConfigureAwait(false);
            }
            else
            {
                sha = await IntegrityService.ComputeFileSha256HexAsync(file, ct).ConfigureAwait(false);
                if (expectedSha256ByFileName is not null && expectedSha256ByFileName.TryGetValue(fi.Name, out var expected))
                {
                    if (IntegrityService.FixedTimeHexEquals(expected, sha))
                    {
                        verifiedCount++;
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
                    verifiedCount++;
                    reason = "Readable; SHA-256 computed";
                }
            }

            bool removed = false;
            if (isBad && removeCorruptOrEmpty)
            {
                try
                {
                    File.Delete(file);
                    removed = true;
                    removedCount++;
                    reclaimed += fi.Length;
                }
                catch (Exception ex)
                {
                    reason += $" (delete failed: {ex.Message})";
                }
            }

            items.Add(new MaintenanceFileReport(file, fi.Length, sha, removed, reason));
        }

        return OperationResult<MaintenanceSummary>.Ok(new MaintenanceSummary(checkedCount, verifiedCount, removedCount, reclaimed, items));
    }
}

public sealed record HqProjectDocument(
    int FormatVersion,
    string Name,
    string CreatedBy,
    DateTimeOffset SavedAtUtc,
    string? Notes,
    IReadOnlyList<string> ReferencedPaths);

public static class ProjectFileFormat
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static void Save(string path, HqProjectDocument doc)
        => PathSafety.AtomicWriteAllText(path, JsonSerializer.Serialize(doc, JsonOptions));

    public static OperationResult<HqProjectDocument> Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return OperationResult<HqProjectDocument>.Fail("PROJ_NOT_FOUND", "Project file not found.");
        try
        {
            var doc = JsonSerializer.Deserialize<HqProjectDocument>(File.ReadAllText(path), JsonOptions);
            return doc is null
                ? OperationResult<HqProjectDocument>.Fail("PROJ_INVALID", "Project file is empty or invalid.")
                : OperationResult<HqProjectDocument>.Ok(doc);
        }
        catch (Exception ex)
        {
            return OperationResult<HqProjectDocument>.Fail("PROJ_READ_ERROR", "Failed to read project file.", ex.Message, ex);
        }
    }
}
