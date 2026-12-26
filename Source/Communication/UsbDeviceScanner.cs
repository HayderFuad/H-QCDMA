using System.Text.Json;
using System.Text.RegularExpressions;
using HQcdma.Core;
using HQcdma.Logging;

namespace HQcdma.Communication;

/// <summary>
/// Cross-platform, strictly read-only USB device inventory scanner.
/// Never modifies drivers, registry, or device state.
/// </summary>
public sealed partial class UsbDeviceScanner : IDeviceTransport
{
    private readonly IProcessRunner _runner;
    private readonly IAppLogger _logger;
    private readonly string _linuxSysfsPath;

    public string TransportName => "USB Inventory (Read-Only)";
    public bool IsSimulated => false;

    [GeneratedRegex(@"VID_([0-9A-Fa-f]{4}).*PID_([0-9A-Fa-f]{4})", RegexOptions.Compiled)]
    private static partial Regex WindowsVidPidRegex();

    public UsbDeviceScanner(IProcessRunner runner, IAppLogger logger, string? linuxSysfsPath = null)
    {
        _runner = runner;
        _logger = logger;
        _linuxSysfsPath = linuxSysfsPath ?? "/sys/bus/usb/devices";
    }

    public async Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "USB device enumeration was canceled.");

        if (OperatingSystem.IsWindows())
            return await EnumerateWindowsUsbAsync(ct).ConfigureAwait(false);

        return EnumerateLinuxSysfs(_linuxSysfsPath, ct);
    }

    public Task<OperationResult<DeviceInfo>> ReadDeviceInfoAsync(DeviceInfo target, CancellationToken ct = default)
        => Task.FromResult(OperationResult<DeviceInfo>.Ok(target));

    private async Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateWindowsUsbAsync(CancellationToken ct)
    {
        const string psCmd = "Get-PnpDevice -Class USB,Ports -PresentOnly -ErrorAction SilentlyContinue | Select-Object FriendlyName,InstanceId,Status,Manufacturer | ConvertTo-Json -Compress";
        try
        {
            var res = await _runner.RunAsync(
                "powershell.exe",
                new[] { "-NoProfile", "-NonInteractive", "-Command", psCmd },
                TimeSpan.FromSeconds(10),
                ct).ConfigureAwait(false);

            if (ct.IsCancellationRequested)
                return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "Windows USB device query was canceled.");
            if (res.TimedOut)
                return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("USB_ENUM_TIMEOUT", "Windows USB device query timed out.");
            if (res.ExitCode != 0)
                return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("USB_ENUM_FAILED", "Windows USB device enumeration failed.", res.StdErr);

            var parsed = ParseWindowsPnpJson(res.StdOut);
            _logger.Info("USB", $"Detected {parsed.Count} USB/Port PnP device(s) on Windows.");
            return OperationResult<IReadOnlyList<DeviceInfo>>.Ok(parsed);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "Windows USB device query was canceled.");
        }
        catch (Exception ex)
        {
            _logger.Warn("USB", "Unexpected error querying Windows USB devices.", ex.Message);
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("USB_ENUM_FAILED", "Unexpected error during Windows USB enumeration.", ex.Message, ex);
        }
    }

    public OperationResult<IReadOnlyList<DeviceInfo>> EnumerateLinuxSysfs(string sysfsRoot, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "USB device enumeration was canceled.");

        if (!Directory.Exists(sysfsRoot))
        {
            _logger.Info("USB", $"USB sysfs path not exposed in this environment: {sysfsRoot}");
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail(
                "USB_SYSFS_UNAVAILABLE",
                $"USB device tree ({sysfsRoot}) is not exposed by this host/container.");
        }

        var list = new List<DeviceInfo>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(sysfsRoot))
            {
                if (ct.IsCancellationRequested)
                    return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "USB device enumeration was canceled.");

                var vidPath = Path.Combine(dir, "idVendor");
                var pidPath = Path.Combine(dir, "idProduct");
                if (!File.Exists(vidPath) || !File.Exists(pidPath))
                    continue;

                var vid = SafeReadTrim(vidPath);
                var pid = SafeReadTrim(pidPath);
                if (string.IsNullOrWhiteSpace(vid) || string.IsNullOrWhiteSpace(pid))
                    continue;

                var mfg = SafeReadTrim(Path.Combine(dir, "manufacturer"));
                var prod = SafeReadTrim(Path.Combine(dir, "product"));
                var id = $"USB-{vid}:{pid}-{Path.GetFileName(dir)}";
                var name = !string.IsNullOrWhiteSpace(prod)
                    ? $"{mfg} {prod}".Trim()
                    : $"USB Device ({vid}:{pid})";

                list.Add(new DeviceInfo(
                    Id: id,
                    DisplayName: name,
                    Transport: DeviceTransportKind.Usb,
                    State: DeviceConnectionState.Connected,
                    Manufacturer: mfg,
                    Product: prod,
                    PortOrEndpoint: dir,
                    VidPid: $"{vid.ToUpperInvariant()}:{pid.ToUpperInvariant()}",
                    AdditionalProperties: new Dictionary<string, string> { ["source"] = "linux sysfs (read-only)" }));
            }

            _logger.Info("USB", $"Detected {list.Count} USB device(s) via sysfs.");
            return OperationResult<IReadOnlyList<DeviceInfo>>.Ok(list);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "USB device enumeration was canceled.");
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.Warn("USB", "Permission denied reading USB sysfs entries.", ex.Message);
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("USB_PERMISSION_DENIED", "Permission denied reading USB device tree.", ex.Message, ex);
        }
        catch (Exception ex)
        {
            _logger.Warn("USB", "Failed reading USB sysfs entries.", ex.Message);
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("USB_ENUM_FAILED", "Failed to read USB device tree.", ex.Message, ex);
        }
    }

    public static IReadOnlyList<DeviceInfo> ParseWindowsPnpJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<DeviceInfo>();

        var result = new List<DeviceInfo>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
                TryAddWindowsEntry(root, result);
            else if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in root.EnumerateArray())
                    TryAddWindowsEntry(item, result);
            }
        }
        catch (JsonException)
        {
            return Array.Empty<DeviceInfo>();
        }
        return result;
    }

    private static void TryAddWindowsEntry(JsonElement el, List<DeviceInfo> output)
    {
        if (el.ValueKind != JsonValueKind.Object) return;
        var name = el.TryGetProperty("FriendlyName", out var fn) ? fn.GetString() : null;
        var instanceId = el.TryGetProperty("InstanceId", out var idEl) ? idEl.GetString() : null;
        var mfg = el.TryGetProperty("Manufacturer", out var mEl) ? mEl.GetString() : null;
        var status = el.TryGetProperty("Status", out var sEl) ? sEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(instanceId) && string.IsNullOrWhiteSpace(name))
            return;

        string? vidPid = null;
        if (!string.IsNullOrWhiteSpace(instanceId))
        {
            var m = WindowsVidPidRegex().Match(instanceId);
            if (m.Success)
                vidPid = $"{m.Groups[1].Value.ToUpperInvariant()}:{m.Groups[2].Value.ToUpperInvariant()}";
        }

        var connState = string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase)
            ? DeviceConnectionState.Connected
            : DeviceConnectionState.Error;

        output.Add(new DeviceInfo(
            Id: instanceId ?? name!,
            DisplayName: name ?? instanceId!,
            Transport: DeviceTransportKind.Usb,
            State: connState,
            Manufacturer: mfg,
            PortOrEndpoint: instanceId,
            VidPid: vidPid,
            AdditionalProperties: new Dictionary<string, string>
            {
                ["source"] = "Windows Get-PnpDevice (read-only)",
                ["pnpStatus"] = status ?? "Unknown"
            }));
    }

    private static string? SafeReadTrim(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var sr = new StreamReader(path);
            var buf = new char[256];
            int n = sr.Read(buf, 0, buf.Length);
            return n <= 0 ? null : new string(buf, 0, n).Trim();
        }
        catch { return null; }
    }
}
