using System.IO.Ports;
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
    string Message);

public sealed class SerialDiagnosticsService
{
    private readonly IAppLogger _logger;

    public SerialDiagnosticsService(IAppLogger logger) => _logger = logger;

    public async Task<OperationResult<SerialProbeResult>> ProbeAsync(
        string portName,
        int baudRate,
        bool queryReadOnlyAti,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        var check = InputValidator.ValidateSerialPortName(portName);
        if (!check.IsSuccess)
            return OperationResult<SerialProbeResult>.Fail(check.Error!.Code, check.Error.Message);

        var safePort = check.Value!;
        return await Task.Run(() =>
        {
            try
            {
                ct.ThrowIfCancellationRequested();
                using var port = new SerialPort(safePort, baudRate, Parity.None, 8, StopBits.One)
                {
                    ReadTimeout = Math.Max(500, (int)timeout.TotalMilliseconds),
                    WriteTimeout = Math.Max(500, (int)timeout.TotalMilliseconds),
                    DtrEnable = true,
                    RtsEnable = true,
                    NewLine = "\r\n"
                };

                port.Open();
                bool? cts = null, dsr = null, cd = null;
                try { cts = port.CtsHolding; } catch { /* not supported on all drivers */ }
                try { dsr = port.DsrHolding; } catch { }
                try { cd = port.CDHolding; } catch { }

                string? ati = null;
                if (queryReadOnlyAti)
                {
                    try
                    {
                        port.DiscardInBuffer();
                        port.Write("ATI\r");
                        Thread.Sleep(250);
                        var raw = port.ReadExisting();
                        ati = string.IsNullOrWhiteSpace(raw) ? "(no response)" : raw.Trim();
                    }
                    catch (TimeoutException)
                    {
                        ati = "(timed out)";
                    }
                    catch (Exception ex)
                    {
                        ati = $"(error: {ex.Message})";
                    }
                }

                port.Close();
                var result = new SerialProbeResult(safePort, baudRate, true, cts, dsr, cd, ati, "Serial port opened and closed cleanly.");
                _logger.Info("Serial", $"Probed {safePort} @ {baudRate} baud successfully.", ati);
                return OperationResult<SerialProbeResult>.Ok(result);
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
            catch (IOException ex)
            {
                _logger.Error("Serial", $"I/O error on serial port {safePort}.", ex.Message);
                return OperationResult<SerialProbeResult>.Fail("SERIAL_IO_ERROR", $"I/O error communicating with {safePort}.", ex.Message, ex);
            }
            catch (PlatformNotSupportedException ex)
            {
                return OperationResult<SerialProbeResult>.Fail("SERIAL_UNSUPPORTED", "Serial port I/O is not supported on this platform.", ex.Message, ex);
            }
            catch (Exception ex)
            {
                _logger.Error("Serial", $"Unexpected serial error on {safePort}.", ex.Message);
                return OperationResult<SerialProbeResult>.Fail("SERIAL_ERROR", $"Failed to probe {safePort}.", ex.Message, ex);
            }
        }, ct).ConfigureAwait(false);
    }
}
