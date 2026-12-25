using System.IO.Compression;
using HQcdma.Configuration;
using HQcdma.Security;
using Xunit;

namespace HQcdma.SecurityTests;

public class SecurityBoundaryTests
{
    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("sub/../../escape.exe")]
    [InlineData("/etc/passwd")]
    [InlineData("foo\0bar")]
    public void PathSafety_BlocksTraversalAndNullBytes(string malicious)
    {
        var root = Path.Combine(Path.GetTempPath(), "hqcdma-safe-root");
        var res = PathSafety.ResolveSafeChildPath(root, malicious);
        Assert.False(res.IsSuccess);
    }

    [Fact]
    public void ArchiveInspector_BlocksZipSlipExtraction()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-sec-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var zipPath = Path.Combine(dir, "slip.zip");
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                var entry = z.CreateEntry("../escaped.txt");
                using var sw = new StreamWriter(entry.Open());
                sw.Write("malicious");
            }

            var outDir = Path.Combine(dir, "out");
            var res = ArchiveInspector.ExtractZipSafely(zipPath, outDir);
            Assert.False(res.IsSuccess);
            Assert.Equal("ZIP_SLIP_BLOCKED", res.Error!.Code);
            Assert.False(File.Exists(Path.Combine(dir, "escaped.txt")));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("ABC; rm -rf /")]
    [InlineData("ABC$(whoami)")]
    [InlineData("ABC|calc")]
    [InlineData("   ")]
    public void InputValidator_RejectsShellInjectionSerials(string bad)
    {
        Assert.False(InputValidator.ValidateDeviceSerial(bad).IsSuccess);
    }

    [Fact]
    public void InputValidator_RejectsNonApkFiles()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"fake-{Guid.NewGuid():N}.exe");
        File.WriteAllText(tmp, "not an apk");
        try
        {
            var res = InputValidator.ValidateApkPath(tmp);
            Assert.False(res.IsSuccess);
            Assert.Equal("APK_EXTENSION", res.Error!.Code);
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    [Fact]
    public void Configuration_RejectsUnsafeOutOfRangeValues()
    {
        var s = ConfigurationManager.CreateDefaults(Path.GetTempPath());
        s.CommandTimeoutSeconds = 9999;
        Assert.False(ConfigurationManager.Validate(s).IsSuccess);

        s.CommandTimeoutSeconds = 30;
        s.SerialBaudRate = 12345;
        Assert.False(ConfigurationManager.Validate(s).IsSuccess);
    }
}
