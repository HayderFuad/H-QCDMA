using HQcdma.Communication;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Protocols;
using Xunit;

namespace HQcdma.UnitTests;

public class Phase2DiagnosticsTests
{
    [Fact]
    public void AdbParser_ParsesVersionOutput()
    {
        var parser = new AdbProtocolParser();
        var ok = parser.ParseAdbVersion(0, "Android Debug Bridge version 1.0.41\nVersion 37.0.1\n", "");
        Assert.True(ok.IsSuccess);
        Assert.Equal("Android Debug Bridge version 1.0.41", ok.Value);

        Assert.False(parser.ParseAdbVersion(0, "   ", "").IsSuccess);
        Assert.False(parser.ParseAdbVersion(1, "", "adb failed").IsSuccess);
    }

    [Theory]
    [InlineData(0, "device\n", "", DeviceConnectionState.Connected)]
    [InlineData(0, "unauthorized\n", "", DeviceConnectionState.Unauthorized)]
    [InlineData(0, "offline\n", "", DeviceConnectionState.Offline)]
    [InlineData(1, "", "error: device unauthorized.", DeviceConnectionState.Unauthorized)]
    [InlineData(1, "", "error: device offline", DeviceConnectionState.Offline)]
    [InlineData(1, "", "error: no devices/emulators found", DeviceConnectionState.Disconnected)]
    public void AdbParser_ParsesGetStateOutput(int exit, string stdout, string stderr, DeviceConnectionState expected)
    {
        Assert.Equal(expected, new AdbProtocolParser().ParseGetStateOutput(exit, stdout, stderr));
    }

    [Theory]
    [InlineData(9600, true)]
    [InlineData(115200, true)]
    [InlineData(921600, true)]
    [InlineData(12345, false)]
    [InlineData(0, false)]
    public void SerialDiagnostics_ValidatesBaudRates(int baud, bool expected)
    {
        Assert.Equal(expected, SerialDiagnosticsService.IsSupportedBaudRate(baud));
    }

    [Fact]
    public void SerialDiagnostics_CleanAtResponseStripsEchoAndStatus()
    {
        var cleaned = SerialDiagnosticsService.CleanAtResponse("ATI\r\nManufacturer: TestCorp\r\nModel: M1\r\nOK\r\n", "ATI");
        Assert.Equal("Manufacturer: TestCorp | Model: M1", cleaned);
        Assert.Null(SerialDiagnosticsService.CleanAtResponse("OK\r\n", "ATI"));
        Assert.Null(SerialDiagnosticsService.CleanAtResponse("+CME ERROR: 100\r\n", "AT+CGMI"));
    }

    [Fact]
    public async Task SerialDiagnostics_RejectsInvalidPortBaudAndCanceledToken()
    {
        var svc = new SerialDiagnosticsService(new StructuredLogger());

        var badPort = await svc.ProbeAsync("BADPORT;rm", 115200, false, TimeSpan.FromSeconds(1));
        Assert.False(badPort.IsSuccess);
        Assert.Equal("PORT_INVALID", badPort.Error!.Code);

        var badBaud = await svc.ProbeAsync(OperatingSystem.IsWindows() ? "COM99" : "/dev/ttyUSB99", 12345, false, TimeSpan.FromSeconds(1));
        Assert.False(badBaud.IsSuccess);
        Assert.Equal("INVALID_BAUD", badBaud.Error!.Code);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var canceled = await svc.ProbeAsync(OperatingSystem.IsWindows() ? "COM99" : "/dev/ttyUSB99", 115200, false, TimeSpan.FromSeconds(1), cts.Token);
        Assert.False(canceled.IsSuccess);
        Assert.Equal("CANCELED", canceled.Error!.Code);
    }

    [Fact]
    public void UsbDeviceScanner_ParsesWindowsPnpJsonObjectAndArray()
    {
        const string single = """{"FriendlyName":"Qualcomm HS-USB Diagnostics 9091 (COM5)","InstanceId":"USB\\VID_05C6&PID_9091\\1234","Status":"OK","Manufacturer":"Qualcomm"}""";
        var one = UsbDeviceScanner.ParseWindowsPnpJson(single);
        Assert.Single(one);
        Assert.Equal("05C6:9091", one[0].VidPid);
        Assert.Equal(DeviceTransportKind.Usb, one[0].Transport);
        Assert.Equal(DeviceConnectionState.Connected, one[0].State);

        const string array = """
            [
              {"FriendlyName":"Android Composite ADB","InstanceId":"USB\\VID_18D1&PID_4EE7\\AB","Status":"OK","Manufacturer":"Google"},
              {"FriendlyName":"Unknown USB Device","InstanceId":"USB\\VID_0000&PID_0002\\0","Status":"Error","Manufacturer":"Unknown"}
            ]
            """;
        var many = UsbDeviceScanner.ParseWindowsPnpJson(array);
        Assert.Equal(2, many.Count);
        Assert.Equal("18D1:4EE7", many[0].VidPid);
        Assert.Equal(DeviceConnectionState.Error, many[1].State);

        Assert.Empty(UsbDeviceScanner.ParseWindowsPnpJson("{not valid json"));
    }

    [Fact]
    public void UsbDeviceScanner_EnumeratesSyntheticLinuxSysfsAndHandlesMissing()
    {
        var logger = new StructuredLogger();
        var scanner = new UsbDeviceScanner(new ProcessRunner(), logger);

        var missing = scanner.EnumerateLinuxSysfs(Path.Combine(Path.GetTempPath(), $"no-usb-{Guid.NewGuid():N}"));
        Assert.False(missing.IsSuccess);
        Assert.Equal("USB_SYSFS_UNAVAILABLE", missing.Error!.Code);

        var root = Path.Combine(Path.GetTempPath(), $"hqcdma-usb-{Guid.NewGuid():N}");
        var devDir = Path.Combine(root, "1-1");
        Directory.CreateDirectory(devDir);
        try
        {
            File.WriteAllText(Path.Combine(devDir, "idVendor"), "18d1\n");
            File.WriteAllText(Path.Combine(devDir, "idProduct"), "4ee7\n");
            File.WriteAllText(Path.Combine(devDir, "manufacturer"), "Google\n");
            File.WriteAllText(Path.Combine(devDir, "product"), "Pixel\n");

            var found = scanner.EnumerateLinuxSysfs(root);
            Assert.True(found.IsSuccess);
            var item = Assert.Single(found.Value!);
            Assert.Equal("18D1:4EE7", item.VidPid);
            Assert.Equal("Google Pixel", item.DisplayName);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
