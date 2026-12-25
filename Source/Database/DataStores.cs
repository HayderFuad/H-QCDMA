using System.Text.Json;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Security;

namespace HQcdma.Database;

public sealed record IntegrityEnvelope<T>(int Version, string Sha256, T Payload);

public sealed record DeviceProfile(
    string Id,
    string Label,
    string? Manufacturer,
    string? Model,
    string? Notes,
    DateTimeOffset LastSeenUtc);

public sealed class OperationHistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly IAppLogger _logger;
    private readonly object _gate = new();
    private List<OperationRecord> _records = new();

    public string FilePath => _filePath;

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

    public void Append(OperationRecord record, int maxEntries = 500)
    {
        lock (_gate)
        {
            _records.Add(record);
            if (_records.Count > maxEntries)
            {
                _records = _records
                    .OrderByDescending(r => r.TimestampUtc)
                    .Take(maxEntries)
                    .OrderBy(r => r.TimestampUtc)
                    .ToList();
            }
            Persist();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _records.Clear();
            Persist();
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
                var env = JsonSerializer.Deserialize<IntegrityEnvelope<List<OperationRecord>>>(raw, JsonOptions);
                if (env?.Payload is null)
                    throw new InvalidDataException("History envelope missing payload.");

                var payloadJson = JsonSerializer.Serialize(env.Payload, JsonOptions);
                var actualHash = IntegrityService.ComputeStringSha256Hex(payloadJson);
                if (!IntegrityService.FixedTimeHexEquals(env.Sha256, actualHash))
                    throw new InvalidDataException("History integrity hash mismatch.");

                _records = env.Payload;
                return OperationResult.Ok();
            }
            catch (Exception ex)
            {
                var quarantine = $"{_filePath}.corrupt.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
                try { File.Move(_filePath, quarantine, overwrite: true); } catch { /* ignore */ }
                _records = new List<OperationRecord>();
                _logger.Warn("Database", "Corrupt history file quarantined and reinitialized.", ex.Message);
                return OperationResult.Fail("HISTORY_CORRUPT", "History store was corrupted and quarantined.", ex.Message, ex);
            }
        }
    }

    private void Persist()
    {
        var payloadJson = JsonSerializer.Serialize(_records, JsonOptions);
        var env = new IntegrityEnvelope<List<OperationRecord>>(1, IntegrityService.ComputeStringSha256Hex(payloadJson), _records);
        PathSafety.AtomicWriteAllText(_filePath, JsonSerializer.Serialize(env, JsonOptions));
    }
}

public sealed class DeviceProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly object _gate = new();
    private List<DeviceProfile> _profiles = new();

    public DeviceProfileStore(string dataDirectory)
    {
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

    public void Upsert(DeviceProfile profile)
    {
        lock (_gate)
        {
            _profiles.RemoveAll(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
            _profiles.Add(profile);
            var payloadJson = JsonSerializer.Serialize(_profiles, JsonOptions);
            var env = new IntegrityEnvelope<List<DeviceProfile>>(1, IntegrityService.ComputeStringSha256Hex(payloadJson), _profiles);
            PathSafety.AtomicWriteAllText(_filePath, JsonSerializer.Serialize(env, JsonOptions));
        }
    }

    private void Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath)) return;
            try
            {
                var env = JsonSerializer.Deserialize<IntegrityEnvelope<List<DeviceProfile>>>(File.ReadAllText(_filePath), JsonOptions);
                if (env?.Payload is null) return;
                var payloadJson = JsonSerializer.Serialize(env.Payload, JsonOptions);
                if (IntegrityService.FixedTimeHexEquals(env.Sha256, IntegrityService.ComputeStringSha256Hex(payloadJson)))
                    _profiles = env.Payload;
            }
            catch
            {
                _profiles = new List<DeviceProfile>();
            }
        }
    }
}
