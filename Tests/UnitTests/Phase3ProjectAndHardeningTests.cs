using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Logging;
using HQcdma.Protocols;
using Xunit;

namespace HQcdma.UnitTests;

public class Phase3ProjectAndHardeningTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-p3u-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void ProjectFormat_CreateSaveAndLoadRoundTrip()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "bench.hqproj");
            var created = ProjectFileFormat.CreateNew("Lab Bench A", "Check ADB", new[] { "/tmp/test.apk" }, "ADB", "COM3", 115200);
            var save = ProjectFileFormat.SaveSafe(path, created);
            Assert.True(save.IsSuccess, save.Error?.Message);

            var load = ProjectFileFormat.Load(path);
            Assert.True(load.IsSuccess, load.Error?.Message);
            Assert.Equal(1, load.Value!.FormatVersion);
            Assert.Equal("Lab Bench A", load.Value.Name);
            Assert.Equal("Check ADB", load.Value.Notes);
            Assert.Equal("ADB", load.Value.SelectedTab);
            Assert.Equal("COM3", load.Value.TargetPort);
            Assert.Equal(115200, load.Value.BaudRate);
            Assert.Single(load.Value.ReferencedPaths);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("project.txt")]
    [InlineData("project.json")]
    [InlineData("project")]
    public void ProjectFormat_RejectsWrongExtension(string filename)
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, filename);
            var save = ProjectFileFormat.SaveSafe(path, ProjectFileFormat.CreateNew("BadExt"));
            Assert.False(save.IsSuccess);
            Assert.Equal("PROJ_EXTENSION", save.Error!.Code);

            File.WriteAllText(path, "{}");
            var load = ProjectFileFormat.Load(path);
            Assert.False(load.IsSuccess);
            Assert.Equal("PROJ_EXTENSION", load.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ProjectFormat_RejectsMissingFileAndDirectory()
    {
        var dir = TempDir();
        try
        {
            var missing = ProjectFileFormat.Load(Path.Combine(dir, "missing.hqproj"));
            Assert.False(missing.IsSuccess);
            Assert.Equal("PROJ_NOT_FOUND", missing.Error!.Code);

            var dirAsFile = Path.Combine(dir, "folder.hqproj");
            Directory.CreateDirectory(dirAsFile);
            var loadDir = ProjectFileFormat.Load(dirAsFile);
            Assert.False(loadDir.IsSuccess);
            Assert.Equal("PROJ_IS_DIRECTORY", loadDir.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("", "PROJ_EMPTY")]
    [InlineData("   \n  ", "PROJ_CORRUPT")]
    [InlineData("{not valid json", "PROJ_CORRUPT")]
    [InlineData("[\"array\"]", "PROJ_INVALID")]
    [InlineData("{}", "PROJ_INVALID")]
    public void ProjectFormat_RejectsEmptyAndCorruptFiles(string content, string expectedCode)
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "bad.hqproj");
            File.WriteAllText(path, content);
            var load = ProjectFileFormat.Load(path);
            Assert.False(load.IsSuccess);
            Assert.Equal(expectedCode, load.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ProjectFormat_RejectsNullBytesInFile()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "bin.hqproj");
            File.WriteAllBytes(path, new byte[] { (byte)'{', 0, (byte)'}' });
            var load = ProjectFileFormat.Load(path);
            Assert.False(load.IsSuccess);
            Assert.Equal("PROJ_CORRUPT", load.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ProjectFormat_RejectsFutureAndNegativeVersions()
    {
        var dir = TempDir();
        try
        {
            var futurePath = Path.Combine(dir, "future.hqproj");
            File.WriteAllText(futurePath, "{\"formatVersion\": 99, \"name\": \"Future\"}");
            var future = ProjectFileFormat.Load(futurePath);
            Assert.False(future.IsSuccess);
            Assert.Equal("PROJ_UNSUPPORTED_VERSION", future.Error!.Code);

            var negPath = Path.Combine(dir, "neg.hqproj");
            File.WriteAllText(negPath, "{\"formatVersion\": -2, \"name\": \"Neg\"}");
            var neg = ProjectFileFormat.Load(negPath);
            Assert.False(neg.IsSuccess);
            Assert.Equal("PROJ_INVALID_VERSION", neg.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ProjectFormat_RejectsVersionZeroAndNormalizesValidV1MissingOptionalFields()
    {
        var dir = TempDir();
        try
        {
            var v0Path = Path.Combine(dir, "legacy_v0.hqproj");
            File.WriteAllText(v0Path, "{\"formatVersion\": 0, \"name\": \"Old Bench\"}");
            var rejected = ProjectFileFormat.Load(v0Path);
            Assert.False(rejected.IsSuccess);
            Assert.Equal("PROJ_INVALID_VERSION", rejected.Error!.Code);

            var v1MinimalPath = Path.Combine(dir, "v1_min.hqproj");
            File.WriteAllText(v1MinimalPath, "{\"formatVersion\": 1, \"name\": \"Valid Bench\"}");
            var load = ProjectFileFormat.Load(v1MinimalPath);
            Assert.True(load.IsSuccess, load.Error?.Message);
            Assert.Equal(1, load.Value!.FormatVersion);
            Assert.Equal("Valid Bench", load.Value.Name);
            Assert.Equal("Unknown", load.Value.CreatedBy);
            Assert.NotNull(load.Value.ReferencedPaths);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ProjectFormat_RejectsInvalidNameAndPreservesOriginalOnFailedSave()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "safe.hqproj");
            var ok = ProjectFileFormat.SaveSafe(path, ProjectFileFormat.CreateNew("Original"));
            Assert.True(ok.IsSuccess);

            var badDoc = new HqProjectDocument(1, "Bad\nName", "Hayder", DateTimeOffset.UtcNow, null, Array.Empty<string>());
            var fail = ProjectFileFormat.SaveSafe(path, badDoc);
            Assert.False(fail.IsSuccess);
            Assert.Equal("PROJ_INVALID_NAME", fail.Error!.Code);

            var reloaded = ProjectFileFormat.Load(path);
            Assert.True(reloaded.IsSuccess);
            Assert.Equal("Original", reloaded.Value!.Name);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ProjectFormat_RejectsOversizedFile()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "huge.hqproj");
            using (var fs = File.Create(path))
                fs.SetLength(ProjectFileFormat.MaxProjectFileBytes + 1024);

            var load = ProjectFileFormat.Load(path);
            Assert.False(load.IsSuccess);
            Assert.Equal("PROJ_TOO_LARGE", load.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ConfigManager_ManagesRecentProjectsWithDedupAndCap()
    {
        var dir = TempDir();
        try
        {
            var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            cfg.Load();

            for (int i = 0; i < 12; i++)
                cfg.AddRecentProject(Path.Combine(dir, $"p{i}.hqproj"));

            Assert.Equal(ConfigurationManager.MaxRecentProjects, cfg.Current.RecentProjects.Count);
            Assert.EndsWith("p11.hqproj", cfg.Current.RecentProjects[0]);

            // Deduplicate & move to front
            var p5 = Path.Combine(dir, "p5.hqproj");
            cfg.AddRecentProject(p5);
            Assert.Equal(ConfigurationManager.MaxRecentProjects, cfg.Current.RecentProjects.Count);
            Assert.Equal(Path.GetFullPath(p5), cfg.Current.RecentProjects[0]);

            // Reload preserves list
            var cfg2 = new ConfigurationManager(dir, logger);
            Assert.True(cfg2.Load().IsSuccess);
            Assert.Equal(Path.GetFullPath(p5), cfg2.Current.RecentProjects[0]);

            cfg2.RemoveRecentProject(p5);
            Assert.DoesNotContain(cfg2.Current.RecentProjects, x => x.EndsWith("p5.hqproj"));

            cfg2.ClearRecentProjects();
            Assert.Empty(cfg2.Current.RecentProjects);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void StructuredLogger_RedactsSensitiveTokensAndPasswords()
    {
        var logger = new StructuredLogger();
        logger.Info("Auth", "Login password=supersecret token=abc123", "Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.xyz");
        var entry = Assert.Single(logger.GetEntries());
        Assert.DoesNotContain("supersecret", entry.Message);
        Assert.DoesNotContain("abc123", entry.Message);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", entry.Details);
        Assert.Contains("[REDACTED]", entry.Message);
        Assert.Contains("[REDACTED]", entry.Details);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(61000)]
    public async Task SerialDiagnostics_RejectsInvalidTimeouts(int timeoutMs)
    {
        var svc = new SerialDiagnosticsService(new StructuredLogger());
        var res = await svc.ProbeAsync("COM3", 115200, false, TimeSpan.FromMilliseconds(timeoutMs));
        Assert.False(res.IsSuccess);
        Assert.Equal("INVALID_TIMEOUT", res.Error!.Code);
    }

    [Fact]
    public void UsbDeviceScanner_RespectsCancellationToken()
    {
        var dir = TempDir();
        try
        {
            var scanner = new UsbDeviceScanner(new ProcessRunner(), new StructuredLogger(), dir);
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var res = scanner.EnumerateLinuxSysfs(dir, cts.Token);
            Assert.False(res.IsSuccess);
            Assert.Equal("CANCELED", res.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }
}
