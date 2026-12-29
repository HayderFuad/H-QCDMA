using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Security;

namespace HQcdma.Communication;

public sealed record SerialProbeResult(
    string PortName,
    int BaudRate,
    bool OpenedSuccessfully,
    bool? CtsHolding,
    bool? DsrHolding,
    bool? CdHolding,
    string? AtiResponse,
    string Message,
    string? ModemManufacturer = null,
    string? ModemModel = null,
    string? ModemFirmware = null);

public sealed class SerialDiagnosticsService
{
    private static readonly int[] SupportedBaudRates = { 9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600 };
    private readonly IAppLogger _logger;

    public SerialDiagnosticsService(IAppLogger logger) => _logger = logger;

    public static bool IsSupportedBaudRate(int baudRate) => Array.IndexOf(SupportedBaudRates, baudRate) >= 0;

    /// <summary>
    /// Cleans standard AT command echo / OK / ERROR wrapper lines from a read-only modem response.
    /// </summary>
    public static string? CleanAtResponse(string? raw, string commandEcho)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var lines = raw.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0
                && !l.Equals(commandEcho, StringComparison.OrdinalIgnoreCase)
                && !l.Equals("OK", StringComparison.OrdinalIgnoreCase)
                && !l.Equals("ERROR", StringComparison.OrdinalIgnoreCase)
                && !l.StartsWith("+CME ERROR", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return lines.Length == 0 ? null : string.Join(" | ", lines);
    }

    public async Task<OperationResult<SerialProbeResult>> ProbeAsync(
        string portName,
        int baudRate,
        bool queryReadOnlyAti,
        TimeSpan timeout,
        CancellationToken ct = default,
        bool dtrEnable = false,
        bool rtsEnable = false)
    {
        var check = InputValidator.ValidateSerialPortName(portName);
        if (!check.IsSuccess)
            return OperationResult<SerialProbeResult>.Fail(check.Error!.Code, check.Error.Message);

        if (!IsSupportedBaudRate(baudRate))
            return OperationResult<SerialProbeResult>.Fail("INVALID_BAUD", $"Unsupported serial baud rate: {baudRate}");

        if (timeout < TimeSpan.FromMilliseconds(100) || timeout > TimeSpan.FromSeconds(60))
            return OperationResult<SerialProbeResult>.Fail("INVALID_TIMEOUT", "Serial probe timeout must be between 100 ms and 60 seconds.");

        if (ct.IsCancellationRequested)
            return OperationResult<SerialProbeResult>.Fail("CANCELED", "Serial port probe was canceled.");

        var safePort = check.Value!;
        int timeoutMs = (int)Math.Ceiling(timeout.TotalMilliseconds);

        try
        {
            return await Task.Run(async () =>
            {
                SerialPort? port = null;
                try
                {
                    ct.ThrowIfCancellationRequested();
                    port = new SerialPort(safePort, baudRate, Parity.None, 8, StopBits.One)
                    {
                        ReadTimeout = timeoutMs,
                        WriteTimeout = timeoutMs,
                        DtrEnable = dtrEnable,
                        RtsEnable = rtsEnable,
                        NewLine = "\r\n"
                    };

                    port.Open();
                    bool? cts = null, dsr = null, cd = null;
                    try { cts = port.CtsHolding; } catch { }
                    try { dsr = port.DsrHolding; } catch { }
                    try { cd = port.CDHolding; } catch { }

                    string? ati = null, mfg = null, model = null, fw = null;
                    if (queryReadOnlyAti)
                    {
                        ati = await QueryReadOnlyAtAsync(port, "ATI", timeout, ct).ConfigureAwait(false);
                        mfg = await QueryReadOnlyAtAsync(port, "AT+CGMI", timeout, ct).ConfigureAwait(false);
                        model = await QueryReadOnlyAtAsync(port, "AT+CGMM", timeout, ct).ConfigureAwait(false);
                        fw = await QueryReadOnlyAtAsync(port, "AT+CGMR", timeout, ct).ConfigureAwait(false);
                    }

                    SafeClose(port);
                    var result = new SerialProbeResult(
                        safePort, baudRate, true, cts, dsr, cd, ati,
                        "Serial port opened and closed cleanly.",
                        mfg, model, fw);
                    _logger.Info("Serial", $"Probed {safePort} @ {baudRate} baud successfully.", ati ?? mfg ?? model);
                    return OperationResult<SerialProbeResult>.Ok(result);
                }
                catch (OperationCanceledException)
                {
                    return OperationResult<SerialProbeResult>.Fail("CANCELED", "Serial port probe was canceled.");
                }
                catch (TimeoutException ex)
                {
                    _logger.Error("Serial", $"Timeout communicating with {safePort}.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_TIMEOUT", $"Timed out waiting for response on {safePort}.", ex.Message, ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _logger.Error("Serial", $"Access denied opening {safePort}.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_ACCESS_DENIED", $"Port {safePort} is in use or access was denied.", ex.Message, ex);
                }
                catch (FileNotFoundException ex)
                {
                    _logger.Error("Serial", $"Serial port {safePort} not found.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_NOT_FOUND", $"Port {safePort} does not exist or driver is missing.", ex.Message, ex);
                }
                catch (ArgumentException ex)
                {
                    _logger.Error("Serial", $"Invalid serial configuration for {safePort}.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_INVALID_CONFIG", $"Invalid serial port parameters for {safePort}.", ex.Message, ex);
                }
                catch (InvalidOperationException ex)
                {
                    _logger.Error("Serial", $"Serial port {safePort} state changed during operation.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_DISCONNECTED", $"Port {safePort} closed or disconnected during operation.", ex.Message, ex);
                }
                catch (IOException ex)
                {
                    _logger.Error("Serial", $"I/O error on serial port {safePort}.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_IO_ERROR", $"I/O error communicating with {safePort}.", ex.Message, ex);
                }
                catch (PlatformNotSupportedException ex)
                {
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_UNSUPPORTED", "Serial port I/O is not supported on this platform.", ex.Message, ex);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.Error("Serial", $"Unexpected serial error on {safePort}.", ex.Message);
                    return OperationResult<SerialProbeResult>.Fail("SERIAL_ERROR", $"Failed to probe {safePort}.", ex.Message, ex);
                }
                finally
                {
                    if (port is not null)
                    {
                        SafeClose(port);
                        try { port.Dispose(); } catch { /* ignore dispose errors on vanished device */ }
                    }
                }
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<SerialProbeResult>.Fail("CANCELED", "Serial port probe was canceled.");
        }
    }

    private static void SafeClose(SerialPort port)
    {
        try
        {
            if (port.IsOpen)
                port.Close();
        }
        catch { /* ignore close errors if USB-Serial adapter vanished */ }
    }

    private static async Task<string?> QueryReadOnlyAtAsync(SerialPort port, string command, TimeSpan timeout, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            port.DiscardInBuffer();
            port.Write(command + "\r");

            var sb = new StringBuilder();
            var sw = Stopwatch.StartNew();
            // Loop reading until a standard AT terminator arrives or configured timeout elapses.
            while (sw.Elapsed < timeout)
            {
                ct.ThrowIfCancellationRequested();
                var chunk = port.ReadExisting();
                if (!string.IsNullOrEmpty(chunk))
                {
                    sb.Append(chunk);
                    var current = sb.ToString();
                    if (HasAtTerminator(current))
                        break;
                    if (sb.Length > 16384)
                        break;
                }
                await Task.Delay(25, ct).ConfigureAwait(false);
            }

            return CleanAtResponse(sb.ToString(), command);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch
        {
            return null;
        }
    }

    public static bool HasAtTerminator(string response)
    {
        if (string.IsNullOrEmpty(response)) return false;
        var lines = response.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var t = line.Trim();
            if (t.Equals("OK", StringComparison.OrdinalIgnoreCase)
                || t.Equals("ERROR", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("+CME ERROR", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("+CMS ERROR", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
