using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;
using Xunit;

namespace HQcdma.UnitTests;

public class ProtocolAndCoreTests
{
    [Fact]
    public void AdbParser_ParsesAllDeviceStates()
    {
        var parser = new AdbProtocolParser();
        const string sample = """
            * daemon started successfully
            List of devices attached
            ABC123	device product:coral model:Pixel_4_XL device:coral
            DEF456	unauthorized usb:1-2
            GHI789	offline
            """;

        var list = parser.ParseDevicesOutput(sample);
        Assert.Equal(3, list.Count);
        Assert.Equal(DeviceConnectionState.Connected, list[0].State);
        Assert.Equal("Pixel 4 XL", list[0].Model);
        Assert.Equal(DeviceConnectionState.Unauthorized, list[1].State);
        Assert.Equal(DeviceConnectionState.Offline, list[2].State);
    }

    [Fact]
    public void AdbParser_ParsesGetPropOutput()
    {
        var parser = new AdbProtocolParser();
        var props = parser.ParseGetPropOutput("[ro.product.manufacturer]: [Google]\n[ro.product.model]: [Pixel 8]\n[ro.build.version.release]: [14]");
        Assert.Equal("Google", props["ro.product.manufacturer"]);
        Assert.Equal("Pixel 8", props["ro.product.model"]);
        Assert.Equal("14", props["ro.build.version.release"]);
    }

    [Theory]
    [InlineData(0, "Success", "", true, null)]
    [InlineData(1, "", "Failure [INSTALL_FAILED_INSUFFICIENT_STORAGE]", false, "INSUFFICIENT_STORAGE")]
    [InlineData(1, "", "Failure [INSTALL_FAILED_VERSION_DOWNGRADE]", false, "VERSION_DOWNGRADE")]
    [InlineData(1, "", "error: device unauthorized", false, "DEVICE_UNAUTHORIZED")]
    public void AdbParser_ClassifiesInstallResults(int code, string stdout, string stderr, bool ok, string? errCode)
    {
        var res = new AdbProtocolParser().ParseInstallResult(code, stdout, stderr);
        Assert.Equal(ok, res.IsSuccess);
        if (!ok) Assert.Equal(errCode, res.Error!.Code);
    }

    [Fact]
    public void ConfigManager_SaveLoadBackupAndRestore()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-cfg-{Guid.NewGuid():N}");
        try
        {
            var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            var settings = ConfigurationManager.CreateDefaults(dir);
            settings.Theme = AppThemeMode.Light;
            settings.CommandTimeoutSeconds = 45;
            Assert.True(cfg.Save(settings).IsSuccess);

            var cfg2 = new ConfigurationManager(dir, logger);
            Assert.True(cfg2.Load().IsSuccess);
            Assert.Equal(AppThemeMode.Light, cfg2.Current.Theme);
            Assert.Equal(45, cfg2.Current.CommandTimeoutSeconds);

            var backupPath = Path.Combine(dir, "backup.json");
            Assert.True(cfg2.CreateBackup(backupPath).IsSuccess);

            // Tamper test
            var tampered = File.ReadAllText(backupPath).Replace("45", "99");
            var tamperedPath = Path.Combine(dir, "tampered.json");
            File.WriteAllText(tamperedPath, tampered);
            Assert.False(cfg2.RestoreBackup(tamperedPath).IsSuccess);

            // Valid restore
            Assert.True(cfg2.RestoreBackup(backupPath).IsSuccess);
            Assert.Equal(45, cfg2.Current.CommandTimeoutSeconds);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void HistoryStore_QuarantinesCorruptFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-hist-{Guid.NewGuid():N}");
        try
        {
            var logger = new StructuredLogger();
            var store = new OperationHistoryStore(dir, logger);
            store.Append(new OperationRecord("1", "Scan", "USB", true, "ok", 10, false, DateTimeOffset.UtcNow));
            Assert.Single(store.GetAll());

            // Corrupt the file
            File.WriteAllText(store.FilePath, "{corrupt json!!!");
            var reload = store.Load();
            Assert.False(reload.IsSuccess);
            Assert.Empty(store.GetAll());
            Assert.Contains(Directory.GetFiles(dir), f => f.Contains(".corrupt."));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task MaintenanceWorkflow_VerifiesAndCleansOnlyConfirmed()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-maint-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var goodFile = Path.Combine(dir, "good.bin");
            File.WriteAllText(goodFile, "hello world");
            var goodHash = await IntegrityService.ComputeFileSha256HexAsync(goodFile);
            var emptyFile = Path.Combine(dir, "empty.bin");
            File.WriteAllBytes(emptyFile, Array.Empty<byte>());
            var tmpFile = Path.Combine(dir, "dl.partial");
            File.WriteAllText(tmpFile, "partial");

            var wf = new DownloadsMaintenanceWorkflow();
            var manifest = new Dictionary<string, string> { ["good.bin"] = goodHash };

            // Dry run keeps all files
            var dry = await wf.RunAsync(dir, manifest, removeCorruptOrEmpty: false);
            Assert.True(dry.IsSuccess);
            Assert.Equal(3, dry.Value!.Checked);
            Assert.Equal(1, dry.Value.Verified);
            Assert.Equal(0, dry.Value.Removed);
            Assert.True(File.Exists(emptyFile));

            // Confirmed cleanup deletes empty & partial, preserves verified good.bin
            var clean = await wf.RunAsync(dir, manifest, removeCorruptOrEmpty: true);
            Assert.True(clean.IsSuccess);
            Assert.Equal(2, clean.Value!.Removed);
            Assert.True(File.Exists(goodFile));
            Assert.False(File.Exists(emptyFile));
            Assert.False(File.Exists(tmpFile));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ProjectFormat_RoundTripsJson()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hqcdma-{Guid.NewGuid():N}.hqproj");
        try
        {
            var doc = new HqProjectDocument(1, "UnitTest", "Hayder Fuad", DateTimeOffset.UtcNow, "notes", new[] { "a.apk" });
            ProjectFileFormat.Save(path, doc);
            var loaded = ProjectFileFormat.Load(path);
            Assert.True(loaded.IsSuccess);
            Assert.Equal("UnitTest", loaded.Value!.Name);
            Assert.Single(loaded.Value.ReferencedPaths);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void AppMetadata_MatchesRequiredBranding()
    {
        Assert.Equal("H-QCDMA", AppMetadata.ProductName);
        Assert.Equal("1.0.0", AppMetadata.Version);
        Assert.Equal("Hayder Fuad", AppMetadata.DeveloperName);
    }
}
