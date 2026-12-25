using System.Diagnostics;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;
using Xunit;

namespace HQcdma.PerformanceTests;

public class ThroughputAndMemoryTests
{
    [Fact]
    public void AdbParser_HandlesThousandDeviceLinesQuickly()
    {
        var parser = new AdbProtocolParser();
        var sb = new System.Text.StringBuilder("List of devices attached\n");
        for (int i = 0; i < 1000; i++)
            sb.Append($"DEV{i:D5}\tdevice product:test model:Device_{i}\n");

        var sw = Stopwatch.StartNew();
        var parsed = parser.ParseDevicesOutput(sb.ToString());
        sw.Stop();

        Assert.Equal(1000, parsed.Count);
        Assert.True(sw.ElapsedMilliseconds < 500, $"Expected <500ms, got {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void StructuredLogger_EnforcesBoundedMemory()
    {
        var logger = new StructuredLogger(logDirectory: null, maxInMemoryEntries: 100);
        for (int i = 0; i < 5000; i++)
            logger.Info("Perf", $"Entry {i}");

        Assert.Equal(100, logger.GetEntries().Count);
    }

    [Fact]
    public void IntegrityService_HashesTenMegabytesQuickly()
    {
        var data = new byte[10 * 1024 * 1024];
        new Random(42).NextBytes(data);
        var sw = Stopwatch.StartNew();
        var hex = IntegrityService.ComputeSha256Hex(data);
        sw.Stop();

        Assert.Equal(64, hex.Length);
        Assert.True(sw.ElapsedMilliseconds < 1500, $"Expected <1500ms, got {sw.ElapsedMilliseconds}ms");
    }
}
