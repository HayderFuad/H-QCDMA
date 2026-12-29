namespace HQcdma.Core;

public static class AppMetadata
{
    public const string ProductName = "H-QCDMA";
    public const string Version = "1.0.0";
    public const string DeveloperName = "Hayder Fuad";
    public const string Copyright = "Copyright © 2026 Hayder Fuad";
    public const string Description = "Independent device management, diagnostics, APK deployment, and maintenance suite.";
    public const string ProjectFileExtension = ".hqproj";
    public const int ConfigSchemaVersion = 1;
}

public enum DeviceConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Detected,
    Unauthorized,
    Authorizing,
    Offline,
    Recovery,
    Sideload,
    Bootloader,
    Rescue,
    NoPermissions,
    Error
}

public enum DeviceTransportKind
{
    Adb,
    SerialPort,
    Usb,
    TestModeSimulated
}

public sealed record DeviceInfo(
    string Id,
    string DisplayName,
    DeviceTransportKind Transport,
    DeviceConnectionState State,
    string? Manufacturer = null,
    string? Model = null,
    string? AndroidVersion = null,
    string? Product = null,
    string? BuildId = null,
    string? PortOrEndpoint = null,
    bool IsSimulatedTestDevice = false,
    IReadOnlyDictionary<string, string>? AdditionalProperties = null,
    string? SdkLevel = null,
    string? SecurityPatch = null,
    string? Hardware = null,
    string? Platform = null,
    string? CpuAbi = null,
    string? VidPid = null,
    string? PnpClass = null,
    string? FriendlyDescription = null)
{
    public DateTimeOffset ObservedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record OperationRecord(
    string Id,
    string OperationType,
    string Target,
    bool Succeeded,
    string Summary,
    long DurationMs,
    bool IsTestMode,
    DateTimeOffset TimestampUtc,
    string? ErrorCode = null);

public sealed record AppError(string Code, string Message, string? Detail = null, Exception? Exception = null);

public sealed class OperationResult<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public AppError? Error { get; }

    private OperationResult(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static OperationResult<T> Ok(T value) => new(true, value, null);
    public static OperationResult<T> Fail(string code, string message, string? detail = null, Exception? ex = null)
        => new(false, default, new AppError(code, message, detail, ex));
}

public sealed class OperationResult
{
    public bool IsSuccess { get; }
    public AppError? Error { get; }

    private OperationResult(bool isSuccess, AppError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static OperationResult Ok() => new(true, null);
    public static OperationResult Fail(string code, string message, string? detail = null, Exception? ex = null)
        => new(false, new AppError(code, message, detail, ex));
}

public interface IErrorHandler
{
    event EventHandler<AppError>? ErrorReported;
    AppError Handle(string code, string userMessage, Exception? ex = null, string? detail = null);
}

public sealed class CentralErrorHandler : IErrorHandler
{
    private readonly List<AppError> _recentErrors = new();
    private readonly object _gate = new();

    public event EventHandler<AppError>? ErrorReported;

    public IReadOnlyList<AppError> GetRecentErrors()
    {
        lock (_gate)
        {
            return _recentErrors.ToArray();
        }
    }

    public AppError Handle(string code, string userMessage, Exception? ex = null, string? detail = null)
    {
        var err = new AppError(code, userMessage, detail ?? ex?.Message, ex);
        lock (_gate)
        {
            _recentErrors.Add(err);
            if (_recentErrors.Count > 200)
                _recentErrors.RemoveAt(0);
        }
        ErrorReported?.Invoke(this, err);
        return err;
    }
}

public sealed class AppEngine
{
    public DateTimeOffset StartedAtUtc { get; } = DateTimeOffset.UtcNow;
    public string DataDirectory { get; }
    public IErrorHandler Errors { get; }

    public AppEngine(string? dataDirectory = null, IErrorHandler? errorHandler = null)
    {
        DataDirectory = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "H-QCDMA")
            : Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(DataDirectory);
        Errors = errorHandler ?? new CentralErrorHandler();
    }

    public TimeSpan Uptime => DateTimeOffset.UtcNow - StartedAtUtc;
}
