using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Channels;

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
/// Thread-safe structured logger with bounded in-memory ring buffer, async background JSONL file sink
/// (named by UTC date: hqcdma-YYYY-MM-DD.jsonl), consistent string enum serialization,
/// and redaction of plain, quoted, JSON, and Bearer secrets.
/// </summary>
public sealed partial class StructuredLogger : IAppLogger, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    // Matches JSON / double-quoted secrets: "password": "val", pwd="val", "token": "a\"b"
    [GeneratedRegex(@"(?i)(?<prefix>""?(?:password|passwd|pwd|secret|token|api[_-]?key|apikey|spc|authorization)""?\s*[:=]\s*"")(?<val>(?:\\.|[^""])*)(?<suffix>"")", RegexOptions.Compiled)]
    private static partial Regex DoubleQuotedSecretRegex();

    // Matches single-quoted secrets: token='xyz999', pwd='a\'b'
    [GeneratedRegex(@"(?i)(?<prefix>(?:password|passwd|pwd|secret|token|api[_-]?key|apikey|spc|authorization)\s*[:=]\s*')(?<val>(?:\\.|[^'])*)(?<suffix>')", RegexOptions.Compiled)]
    private static partial Regex SingleQuotedSecretRegex();

    // Matches unquoted key=val or key: val pairs (skips already-redacted values or opening quotes)
    [GeneratedRegex(@"(?i)(?<prefix>\b(?:password|passwd|pwd|secret|token|api[_-]?key|apikey|spc)\s*[:=]\s*)(?!""|'|\s*\[REDACTED\])(?<val>[^\s,;""'{}]+)", RegexOptions.Compiled)]
    private static partial Regex UnquotedSecretRegex();

    [GeneratedRegex(@"(?i)\bbearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.Compiled)]
    private static partial Regex BearerRegex();

    private readonly Queue<LogEntry> _buffer = new();
    private readonly object _gate = new();
    private readonly int _maxEntries;
    private readonly string? _logDirectory;
    private readonly Channel<LogEntry>? _fileChannel;
    private readonly Task? _writerTask;
    private volatile bool _disposed;

    public event EventHandler<LogEntry>? EntryWritten;
    public event EventHandler<string>? WriteErrorOccurred;
    public string? LastWriteError { get; private set; }

    public StructuredLogger(string? logDirectory = null, int maxInMemoryEntries = 2000, int fileQueueCapacity = 4096)
    {
        _maxEntries = Math.Max(50, maxInMemoryEntries);
        if (!string.IsNullOrWhiteSpace(logDirectory))
        {
            _logDirectory = Path.GetFullPath(logDirectory);
            Directory.CreateDirectory(_logDirectory);
            _fileChannel = Channel.CreateBounded<LogEntry>(new BoundedChannelOptions(Math.Max(64, fileQueueCapacity))
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest
            });
            _writerTask = Task.Run(ProcessFileQueueAsync);
        }
    }

    public static string RedactSensitive(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var s = BearerRegex().Replace(text, "Bearer [REDACTED]");
        s = DoubleQuotedSecretRegex().Replace(s, "${prefix}[REDACTED]${suffix}");
        s = SingleQuotedSecretRegex().Replace(s, "${prefix}[REDACTED]${suffix}");
        s = UnquotedSecretRegex().Replace(s, "${prefix}[REDACTED]");
        return s;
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
        }

        if (_fileChannel is not null && !_disposed)
        {
            _fileChannel.Writer.TryWrite(entry);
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

    public bool Flush(TimeSpan timeout)
    {
        if (_fileChannel is null || _writerTask is null)
            return true;
        _fileChannel.Writer.TryComplete();
        try
        {
            return _writerTask.Wait(timeout);
        }
        catch
        {
            return false;
        }
    }

    private async Task ProcessFileQueueAsync()
    {
        if (_fileChannel is null || _logDirectory is null) return;
        try
        {
            await foreach (var entry in _fileChannel.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                try
                {
                    // File names use UTC date (hqcdma-YYYY-MM-DD.jsonl) for deterministic cross-timezone ordering.
                    var path = Path.Combine(_logDirectory, $"hqcdma-{entry.TimestampUtc:yyyy-MM-dd}.jsonl");
                    var line = JsonSerializer.Serialize(entry, JsonOptions) + Environment.NewLine;
                    await File.AppendAllTextAsync(path, line).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    var err = $"Log file write failed: {ex.Message}";
                    LastWriteError = err;
                    WriteErrorOccurred?.Invoke(this, err);
                }
            }
        }
        catch (Exception ex)
        {
            var err = $"Log writer loop stopped: {ex.Message}";
            LastWriteError = err;
            WriteErrorOccurred?.Invoke(this, err);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_fileChannel is not null)
        {
            _fileChannel.Writer.TryComplete();
            try { _writerTask?.Wait(TimeSpan.FromSeconds(2)); } catch { /* best-effort flush on dispose */ }
        }
    }
}
