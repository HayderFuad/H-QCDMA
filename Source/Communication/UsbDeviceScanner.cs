using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HQcdma.Core;
using HQcdma.Logging;

namespace HQcdma.Communication;

/// <summary>
/// Fast, native Windows SetupAPI PnP device enumerator (zero PowerShell spawn, typically &lt; 30ms).
/// Covers WPD (MTP/PTP phones), AndroidUsbDeviceClass, Modem, Ports (COM), and filtered USB devices.
/// </summary>
internal static class WindowsSetupApiEnumerator
{
    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint DIGCF_ALLCLASSES = 0x00000004;

    private const uint SPDRP_DEVICEDESC = 0x00000000;
    private const uint SPDRP_CLASS = 0x00000007;
    private const uint SPDRP_MFG = 0x0000000B;
    private const uint SPDRP_FRIENDLYNAME = 0x0000000C;

    private const uint DN_HAS_PROBLEM = 0x00000400;

    private static readonly IntPtr InvalidHandle = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        uint property,
        out uint propertyRegDataType,
        byte[] propertyBuffer,
        uint propertyBufferSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        char[] deviceInstanceId,
        uint deviceInstanceIdSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("cfgmgr32.dll", SetLastError = true)]
    private static extern int CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);

    public sealed record RawPnpRecord(string InstanceId, string PnpClass, string FriendlyName, string Manufacturer, string Status, uint ProblemCode);

    public static IReadOnlyList<RawPnpRecord> EnumeratePresent(CancellationToken ct = default)
    {
        var list = new List<RawPnpRecord>();
        if (!OperatingSystem.IsWindows())
            return list;

        var hDevInfo = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (hDevInfo == InvalidHandle || hDevInfo == IntPtr.Zero)
            throw new IOException($"SetupDiGetClassDevsW failed (Win32 error {Marshal.GetLastWin32Error()}).");

        try
        {
            var devData = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            var idBuf = new char[1024];
            var propBuf = new byte[2048];

            for (uint idx = 0; SetupDiEnumDeviceInfo(hDevInfo, idx, ref devData); idx++)
            {
                ct.ThrowIfCancellationRequested();

                string pnpClass = GetPropertyString(hDevInfo, ref devData, SPDRP_CLASS, propBuf) ?? string.Empty;
                if (!UsbDeviceScanner.IsRelevantPnpClass(pnpClass))
                    continue;

                string instanceId = GetInstanceId(hDevInfo, ref devData, idBuf) ?? string.Empty;
                string friendly = GetPropertyString(hDevInfo, ref devData, SPDRP_FRIENDLYNAME, propBuf)
                    ?? GetPropertyString(hDevInfo, ref devData, SPDRP_DEVICEDESC, propBuf)
                    ?? instanceId;
                string mfg = GetPropertyString(hDevInfo, ref devData, SPDRP_MFG, propBuf) ?? string.Empty;

                uint problem = 0;
                string status = "OK";
                if (CM_Get_DevNode_Status(out uint nodeStatus, out uint probCode, devData.DevInst, 0) == 0
                    && (nodeStatus & DN_HAS_PROBLEM) != 0)
                {
                    problem = probCode;
                    status = $"Error ({probCode})";
                }

                list.Add(new RawPnpRecord(instanceId, pnpClass, friendly, mfg, status, problem));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(hDevInfo);
        }

        return list;
    }

    private static string? GetInstanceId(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, char[] buffer)
    {
        if (!SetupDiGetDeviceInstanceIdW(hDevInfo, ref devData, buffer, (uint)buffer.Length, out uint required) || required == 0)
            return null;
        int len = (int)Math.Min(required, buffer.Length);
        return new string(buffer, 0, len).TrimEnd('\0').Trim();
    }

    private static string? GetPropertyString(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, uint prop, byte[] buffer)
    {
        if (!SetupDiGetDeviceRegistryPropertyW(hDevInfo, ref devData, prop, out _, buffer, (uint)buffer.Length, out uint required) || required == 0)
            return null;
        int bytes = (int)Math.Min(required, buffer.Length);
        var text = Encoding.Unicode.GetString(buffer, 0, bytes).TrimEnd('\0');
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}

/// <summary>
/// Cross-platform, strictly read-only USB / WPD / Android / Modem / Ports inventory scanner.
/// Uses native Windows SetupAPI (fast, zero PowerShell timeout) or Linux sysfs.
/// </summary>
public sealed partial class UsbDeviceScanner : IDeviceTransport
{
    private static readonly HashSet<string> RelevantPnpClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "WPD",
        "AndroidUsbDeviceClass",
        "Modem",
        "Ports",
        "USB"
    };

    private static readonly HashSet<string> KnownMobileVendorIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "339B", // Honor / Huawei
        "12D1", // Huawei
        "04E8", // Samsung
        "18D1", // Google
        "2717", // Xiaomi
        "1004", // LG
        "22B8", // Motorola
        "2A70", // OnePlus
        "05C6", // Qualcomm
        "0FCE", // Sony
        "22D9", // Oppo / Realme
        "2D95", // Vivo
        "19D2", // ZTE
        "0E8D", // MediaTek
        "1782", // Unisoc / Spreadtrum
        "0BB4", // HTC
        "17EF"  // Lenovo
    };

    private readonly IProcessRunner _runner;
    private readonly IAppLogger _logger;
    private readonly string _linuxSysfsPath;

    public string TransportName => "USB / WPD / Modem Inventory (Read-Only)";
    public bool IsSimulated => false;

    [GeneratedRegex(@"VID_([0-9A-Fa-f]{4}).*PID_([0-9A-Fa-f]{4})", RegexOptions.Compiled)]
    private static partial Regex WindowsVidPidRegex();

    [GeneratedRegex(@"\((COM[1-9]\d{0,3})\)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ComPortInNameRegex();

    public UsbDeviceScanner(IProcessRunner runner, IAppLogger logger, string? linuxSysfsPath = null)
    {
        _runner = runner;
        _logger = logger;
        _linuxSysfsPath = linuxSysfsPath ?? "/sys/bus/usb/devices";
    }

    public static bool IsRelevantPnpClass(string? pnpClass)
        => !string.IsNullOrWhiteSpace(pnpClass) && RelevantPnpClasses.Contains(pnpClass.Trim());

    public static bool IsNoiseUsbDevice(string? pnpClass, string? friendlyName, string? instanceId)
    {
        if (!string.Equals(pnpClass, "USB", StringComparison.OrdinalIgnoreCase))
            return false;

        var name = (friendlyName ?? string.Empty).ToLowerInvariant();
        var id = (instanceId ?? string.Empty).ToUpperInvariant();
        return id.Contains("ROOT_HUB")
            || id.StartsWith("PCI\\", StringComparison.Ordinal)
            || name.Contains("root hub")
            || name.Contains("host controller")
            || name.Contains("generic usb hub")
            || name.Contains("usb composite device");
    }

    public static bool IsLikelyMobilePhone(DeviceInfo device)
    {
        if (string.Equals(device.PnpClass, "WPD", StringComparison.OrdinalIgnoreCase)
            || string.Equals(device.PnpClass, "AndroidUsbDeviceClass", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!string.IsNullOrWhiteSpace(device.VidPid))
        {
            var vid = device.VidPid.Split(':', 2)[0];
            if (KnownMobileVendorIds.Contains(vid))
                return true;
        }
        return false;
    }

    public static string? ExtractComPortFromName(string? friendlyName)
    {
        if (string.IsNullOrWhiteSpace(friendlyName)) return null;
        var m = ComPortInNameRegex().Match(friendlyName);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
    }

    public static IReadOnlyList<string> BuildScanHints(IReadOnlyList<DeviceInfo> discoveredDevices)
    {
        var hints = new List<string>();
        bool hasAdb = discoveredDevices.Any(d => d.Transport == DeviceTransportKind.Adb && !d.IsSimulatedTestDevice);
        if (!hasAdb)
        {
            var wpdPhones = discoveredDevices
                .Where(d => d.Transport == DeviceTransportKind.Usb && IsLikelyMobilePhone(d))
                .ToList();
            if (wpdPhones.Count > 0)
            {
                var summary = string.Join(", ", wpdPhones.Select(p =>
                    !string.IsNullOrWhiteSpace(p.VidPid) ? $"{p.DisplayName} ({p.VidPid})" : p.DisplayName).Distinct());
                hints.Add($"HINT: Mobile device detected in {wpdPhones[0].PnpClass ?? "USB/MTP"} mode ({summary}) with no ADB interface exposed. Enable Developer Options → USB Debugging on the phone (and set USB mode to File Transfer + ADB / accept the RSA prompt), then rescan.");
            }
        }
        return hints;
    }

    public Task<OperationResult<IReadOnlyList<DeviceInfo>>> EnumerateDevicesAsync(CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return Task.FromResult(OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "USB device enumeration was canceled."));

        if (OperatingSystem.IsWindows())
            return Task.FromResult(EnumerateWindowsNative(ct));

        return Task.FromResult(EnumerateLinuxSysfs(_linuxSysfsPath, ct));
    }

    public Task<OperationResult<DeviceInfo>> ReadDeviceInfoAsync(DeviceInfo target, CancellationToken ct = default)
        => Task.FromResult(OperationResult<DeviceInfo>.Fail("UNSUPPORTED_OPERATION", "Passive USB PnP entries do not expose deep device info without ADB or an explicit serial AT probe."));

    private OperationResult<IReadOnlyList<DeviceInfo>> EnumerateWindowsNative(CancellationToken ct)
    {
        try
        {
            var raw = WindowsSetupApiEnumerator.EnumeratePresent(ct);
            var list = new List<DeviceInfo>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in raw)
            {
                if (IsNoiseUsbDevice(r.PnpClass, r.FriendlyName, r.InstanceId))
                    continue;

                var dedupKey = string.IsNullOrWhiteSpace(r.InstanceId) ? r.FriendlyName : r.InstanceId;
                if (!seenIds.Add(dedupKey))
                    continue;

                string? vidPid = TryExtractVidPid(r.InstanceId);
                var state = string.Equals(r.Status, "OK", StringComparison.OrdinalIgnoreCase)
                    ? DeviceConnectionState.Detected
                    : DeviceConnectionState.Error;

                var comPort = string.Equals(r.PnpClass, "Ports", StringComparison.OrdinalIgnoreCase)
                    ? ExtractComPortFromName(r.FriendlyName)
                    : null;

                var extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["source"] = "Windows SetupAPI (native, read-only)",
                    ["pnpClass"] = r.PnpClass,
                    ["pnpStatus"] = r.Status
                };
                if (comPort is not null) extra["comPort"] = comPort;
                if (r.ProblemCode != 0) extra["problemCode"] = r.ProblemCode.ToString();

                list.Add(new DeviceInfo(
                    Id: dedupKey,
                    DisplayName: !string.IsNullOrWhiteSpace(r.FriendlyName) ? r.FriendlyName : dedupKey,
                    Transport: DeviceTransportKind.Usb,
                    State: state,
                    Manufacturer: string.IsNullOrWhiteSpace(r.Manufacturer) ? null : r.Manufacturer,
                    PortOrEndpoint: comPort ?? r.InstanceId,
                    VidPid: vidPid,
                    PnpClass: r.PnpClass,
                    FriendlyDescription: r.FriendlyName,
                    AdditionalProperties: extra));
            }

            _logger.Info("USB", $"Detected {list.Count} relevant PnP device(s) natively via SetupAPI.");
            return OperationResult<IReadOnlyList<DeviceInfo>>.Ok(list);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("CANCELED", "Windows USB device query was canceled.");
        }
        catch (Exception ex)
        {
            _logger.Warn("USB", "Native SetupAPI enumeration failed.", ex.Message);
            return OperationResult<IReadOnlyList<DeviceInfo>>.Fail("USB_ENUM_FAILED", "Windows USB device enumeration failed.", ex.Message, ex);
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
                var vidPid = $"{vid.ToUpperInvariant()}:{pid.ToUpperInvariant()}";
                var id = $"USB-{vid}:{pid}-{Path.GetFileName(dir)}";
                var name = !string.IsNullOrWhiteSpace(prod)
                    ? $"{mfg} {prod}".Trim()
                    : $"USB Device ({vidPid})";

                list.Add(new DeviceInfo(
                    Id: id,
                    DisplayName: name,
                    Transport: DeviceTransportKind.Usb,
                    State: DeviceConnectionState.Detected,
                    Manufacturer: mfg,
                    Product: prod,
                    PortOrEndpoint: dir,
                    VidPid: vidPid,
                    PnpClass: "USB",
                    FriendlyDescription: name,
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

    public static IReadOnlyList<DeviceInfo> ParseWindowsPnpJson(string? json)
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
        var pnpClass = el.TryGetProperty("Class", out var cEl) ? cEl.GetString() : "USB";
        if (string.IsNullOrWhiteSpace(instanceId) && string.IsNullOrWhiteSpace(name))
            return;

        if (!IsRelevantPnpClass(pnpClass) || IsNoiseUsbDevice(pnpClass, name, instanceId))
            return;

        string? vidPid = TryExtractVidPid(instanceId);
        var connState = string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase)
            ? DeviceConnectionState.Detected
            : DeviceConnectionState.Error;

        output.Add(new DeviceInfo(
            Id: instanceId ?? name!,
            DisplayName: name ?? instanceId!,
            Transport: DeviceTransportKind.Usb,
            State: connState,
            Manufacturer: mfg,
            PortOrEndpoint: instanceId,
            VidPid: vidPid,
            PnpClass: pnpClass,
            FriendlyDescription: name,
            AdditionalProperties: new Dictionary<string, string>
            {
                ["source"] = "Windows PnP JSON (read-only)",
                ["pnpStatus"] = status ?? "Unknown",
                ["pnpClass"] = pnpClass ?? "USB"
            }));
    }

    internal static string? TryExtractVidPid(string? instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId)) return null;
        var m = WindowsVidPidRegex().Match(instanceId);
        return m.Success ? $"{m.Groups[1].Value.ToUpperInvariant()}:{m.Groups[2].Value.ToUpperInvariant()}" : null;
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
