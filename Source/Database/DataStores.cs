using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Security;

namespace HQcdma.Database;

/// <summary>
/// Note: Despite the legacy namespace name H-QCDMA.Database, persistence uses atomic local JSON files
/// protected by SHA-256 integrity envelopes over the raw UTF-8 payload JSON (not an external DB engine).
/// </summary>
public sealed record IntegrityEnvelope<T>(int Version, string Sha256, T Payload);

public sealed record DeviceProfile(
    string Id,
    string Label,
    string? Manufacturer,
    string? Model,
    string? Notes,
    DateTimeOffset LastSeenUtc);

public static class RawJsonEnvelope
{
    public static readonly JsonSerializerOptions DefaultOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Writes an envelope whose Sha256 is computed over the exact raw UTF-8 payload JSON value,
    /// so future model/schema changes never break integrity verification of existing files.
    /// </summary>
    public static string Serialize<T>(int version, T payload, string payloadPropertyName = "Payload", JsonSerializerOptions? options = null)
    {
        var opts = options ?? DefaultOptions;
        var rawPayload = JsonSerializer.Serialize(payload, opts);
        var sha = IntegrityService.ComputeStringSha256Hex(rawPayload);

        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("Version", version);
            writer.WriteString("Sha256", sha);
            writer.WritePropertyName(payloadPropertyName);
            writer.WriteRawValue(rawPayload);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    public static OperationResult<T> DeserializeAndVerify<T>(string rawFileJson, string payloadPropertyName = "Payload", JsonSerializerOptions? options = null)
    {
        var opts = options ?? DefaultOptions;
        using var doc = JsonDocument.Parse(rawFileJson, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 32
        });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return OperationResult<T>.Fail("ENVELOPE_INVALID", "Integrity envelope must be a JSON object.");

        if (!root.TryGetProperty("Sha256", out var shaEl) || shaEl.ValueKind != JsonValueKind.String)
            return OperationResult<T>.Fail("ENVELOPE_NO_HASH", "Integrity envelope is missing Sha256 field.");

        if (!root.TryGetProperty(payloadPropertyName, out var payloadEl))
            return OperationResult<T>.Fail("ENVELOPE_NO_PAYLOAD", $"Integrity envelope is missing '{payloadPropertyName}' field.");

        var expectedSha = shaEl.GetString() ?? string.Empty;
        var rawPayloadText = payloadEl.GetRawText();

        // Primary check: SHA-256 directly over persisted raw payload JSON (schema-evolution safe).
        var rawHash = IntegrityService.ComputeStringSha256Hex(rawPayloadText);
        bool hashOk = IntegrityService.FixedTimeHexEquals(expectedSha, rawHash);

        // Secondary canonical check for whitespace-only formatting differences introduced by indented writers
        // (e.g., envelopes written by v1.0.0 where Payload was serialized before embedding with extra indentation).
        if (!hashOk)
        {
            var normalized = JsonSerializer.Serialize(payloadEl, opts);
            hashOk = IntegrityService.FixedTimeHexEquals(expectedSha, IntegrityService.ComputeStringSha256Hex(normalized));
        }

        if (!hashOk)
            return OperationResult<T>.Fail("HASH_MISMATCH", "Integrity check (SHA-256) failed.");

        var payload = payloadEl.Deserialize<T>(opts);
        return payload is null
            ? OperationResult<T>.Fail("PAYLOAD_NULL", $"Envelope '{payloadPropertyName}' deserialized to null.")
            : OperationResult<T>.Ok(payload);
    }
}

public sealed class OperationHistoryStore
{
    private readonly string _filePath;
    private readonly IAppLogger _logger;
    private readonly object _gate = new();
    private List<OperationRecord> _records = new();

    public string FilePath => _filePath;
    public string? LastError { get; private set; }

    public OperationHistoryStore(string dataDirectory, IAppLogger logger)
    {
        _logger = logger;
        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "history.json");
        Load();
    }

    public IReadOnlyList<OperationRecord> GetAll()
    {
        lock (_gate)
        {
            return _records.OrderByDescending(r => r.TimestampUtc).ToArray();
        }
    }

    public OperationRecord? GetLatest()
    {
        lock (_gate)
        {
            return _records.Count == 0 ? null : _records.OrderByDescending(r => r.TimestampUtc).First();
        }
    }

    public OperationResult Append(OperationRecord record, int maxEntries = 500)
    {
        int cap = Math.Max(1, maxEntries);
        lock (_gate)
        {
            var candidate = new List<OperationRecord>(_records) { record };
            if (candidate.Count > cap)
            {
                candidate = candidate
                    .OrderByDescending(r => r.TimestampUtc)
                    .Take(cap)
                    .OrderBy(r => r.TimestampUtc)
                    .ToList();
            }

            try
            {
                Persist(candidate);
                _records = candidate;
                LastError = null;
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                _logger.Error("Database", "Failed to persist operation history; in-memory state unchanged.", ex.Message);
                return OperationResult.Fail("HISTORY_SAVE_FAILED", "Failed to persist operation history.", ex.Message, ex);
            }
        }
    }

    public OperationResult Clear()
    {
        lock (_gate)
        {
            var empty = new List<OperationRecord>();
            try
            {
                Persist(empty);
                _records = empty;
                LastError = null;
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                _logger.Error("Database", "Failed to clear operation history; in-memory state unchanged.", ex.Message);
                return OperationResult.Fail("HISTORY_CLEAR_FAILED", "Failed to clear operation history.", ex.Message, ex);
            }
        }
    }

    public OperationResult Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                _records = new List<OperationRecord>();
                return OperationResult.Ok();
            }

            try
            {
                var raw = File.ReadAllText(_filePath);
                var verified = RawJsonEnvelope.DeserializeAndVerify<List<OperationRecord>>(raw, "Payload");
                if (!verified.IsSuccess)
                    throw new InvalidDataException(verified.Error!.Message);

                _records = verified.Value!;
                LastError = null;
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                QuarantineCorruptFile(_filePath, _logger);
                _records = new List<OperationRecord>();
                LastError = ex.Message;
                return OperationResult.Fail("HISTORY_CORRUPT", "History store was corrupted and quarantined.", ex.Message, ex);
            }
        }
    }

    private void Persist(List<OperationRecord> records)
    {
        var json = RawJsonEnvelope.Serialize(1, records, "Payload");
        PathSafety.AtomicWriteAllText(_filePath, json);
    }

    internal static bool QuarantineCorruptFile(string path, IAppLogger? logger)
    {
        try
        {
            var dest = $"{path}.corrupt.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
            File.Move(path, dest, overwrite: false);
            logger?.Warn("Database", $"Corrupt file quarantined: {Path.GetFileName(dest)}");
            return true;
        }
        catch (Exception ex)
        {
            logger?.Error("Database", $"Failed to quarantine corrupt file {Path.GetFileName(path)}.", ex.Message);
            return false;
        }
    }
}

public sealed class DeviceProfileStore
{
    private readonly string _filePath;
    private readonly IAppLogger? _logger;
    private readonly object _gate = new();
    private List<DeviceProfile> _profiles = new();
    private bool _writeProtected;

    public string FilePath => _filePath;
    public string? LastError { get; private set; }
    public bool IsWriteProtectedDueToError => _writeProtected;

    public DeviceProfileStore(string dataDirectory, IAppLogger? logger = null)
    {
        _logger = logger;
        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "device_profiles.json");
        Load();
    }

    public IReadOnlyList<DeviceProfile> GetAll()
    {
        lock (_gate)
        {
            return _profiles.OrderByDescending(p => p.LastSeenUtc).ToArray();
        }
    }

    public OperationResult Upsert(DeviceProfile profile)
    {
        lock (_gate)
        {
            if (_writeProtected)
            {
                const string msg = "Device profiles file could not be safely quarantined; refusing to overwrite existing data.";
                _logger?.Error("Database", msg, _filePath);
                return OperationResult.Fail("PROFILES_WRITE_PROTECTED", msg);
            }

            var candidate = new List<DeviceProfile>(_profiles);
            candidate.RemoveAll(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
            candidate.Add(profile);

            try
            {
                var json = RawJsonEnvelope.Serialize(1, candidate, "Payload");
                PathSafety.AtomicWriteAllText(_filePath, json);
                _profiles = candidate;
                LastError = null;
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                _logger?.Error("Database", "Failed to save device profiles; in-memory state unchanged.", ex.Message);
                return OperationResult.Fail("PROFILES_SAVE_FAILED", "Failed to persist device profiles.", ex.Message, ex);
            }
        }
    }

    public OperationResult Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                _profiles = new List<DeviceProfile>();
                _writeProtected = false;
                return OperationResult.Ok();
            }

            try
            {
                var raw = File.ReadAllText(_filePath);
                var verified = RawJsonEnvelope.DeserializeAndVerify<List<DeviceProfile>>(raw, "Payload");
                if (!verified.IsSuccess)
                    throw new InvalidDataException(verified.Error!.Message);

                _profiles = verified.Value!;
                _writeProtected = false;
                LastError = null;
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                bool quarantined = OperationHistoryStore.QuarantineCorruptFile(_filePath, _logger);
                _writeProtected = !quarantined;
                _profiles = new List<DeviceProfile>();
                LastError = ex.Message;
                _logger?.Warn("Database", quarantined
                    ? "Corrupt device_profiles.json quarantined and reinitialized."
                    : "Corrupt device_profiles.json could NOT be quarantined; writes disabled to prevent data loss.", ex.Message);
                return OperationResult.Fail("PROFILES_CORRUPT", "Device profile store was corrupted and quarantined.", ex.Message, ex);
            }
        }
    }
}
