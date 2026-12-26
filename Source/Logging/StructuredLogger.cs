using System.Text.Json;
using System.Text.RegularExpressions;

namespace HQcdma.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error
}

public sealed record LogEntry(
    DateTimeOffset TimestampUtc,
    LogLevel Level,
    string Category,
    string Message,
    string? Details = null);

public interface IAppLogger
{
    event EventHandler<LogEntry>? EntryWritten;
    IReadOnlyList<LogEntry> GetEntries();
    void Log(LogLevel level, string category, string message, string? details = null);
    void Info(string category, string message, string? details = null);
    void Warn(string category, string message, string? details = null);
    void Error(string category, string message, string? details = null);
    void Debug(string category, string message, string? details = null);
    void ClearInMemory();
}

/// <summary>
/// Thread-safe structured logger with bounded in-memory ring buffer, daily JSONL file sink,
/// and basic redaction of accidental credential/token values.
/// </summary>
public sealed partial class StructuredLogger : IAppLogger
{
    [GeneratedRegex(@"(?i)(password|passwd|pwd|secret|token|api[_-]?key|spc)\s*[:=]\s*[^\s,;""']+", RegexOptions.Compiled)]
    private static partial Regex SecretPairRegex();

    [GeneratedRegex(@"(?i)bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.Compiled)]
    private static partial Regex BearerRegex();

    private readonly Queue<LogEntry> _buffer = new();
    private readonly object _gate = new();
    private readonly int _maxEntries;
    private readonly string? _logDirectory;

    public event EventHandler<LogEntry>? EntryWritten;

    public StructuredLogger(string? logDirectory = null, int maxInMemoryEntries = 2000)
    {
        _maxEntries = Math.Max(50, maxInMemoryEntries);
        if (!string.IsNullOrWhiteSpace(logDirectory))
        {
            _logDirectory = Path.GetFullPath(logDirectory);
            Directory.CreateDirectory(_logDirectory);
        }
    }

    public static string RedactSensitive(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var s = SecretPairRegex().Replace(text, "$1=[REDACTED]");
        return BearerRegex().Replace(s, "Bearer [REDACTED]");
    }

    public IReadOnlyList<LogEntry> GetEntries()
    {
        lock (_gate)
        {
            return _buffer.ToArray();
        }
    }

    public void Log(LogLevel level, string category, string message, string? details = null)
    {
        var entry = new LogEntry(
            DateTimeOffset.UtcNow,
            level,
            string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
            RedactSensitive(message),
            details is null ? null : RedactSensitive(details));

        lock (_gate)
        {
            _buffer.Enqueue(entry);
            while (_buffer.Count > _maxEntries)
                _buffer.Dequeue();

            if (_logDirectory is not null)
            {
                try
                {
                    var path = Path.Combine(_logDirectory, $"hqcdma-{entry.TimestampUtc:yyyy-MM-dd}.jsonl");
                    var line = JsonSerializer.Serialize(entry) + Environment.NewLine;
                    File.AppendAllText(path, line);
                }
                catch
                {
                    // Avoid crashing the app if the log disk is temporarily read-only.
                }
            }
        }

        EntryWritten?.Invoke(this, entry);
    }

    public void Info(string category, string message, string? details = null) => Log(LogLevel.Info, category, message, details);
    public void Warn(string category, string message, string? details = null) => Log(LogLevel.Warning, category, message, details);
    public void Error(string category, string message, string? details = null) => Log(LogLevel.Error, category, message, details);
    public void Debug(string category, string message, string? details = null) => Log(LogLevel.Debug, category, message, details);

    public void ClearInMemory()
    {
        lock (_gate)
        {
            _buffer.Clear();
        }
    }
}
