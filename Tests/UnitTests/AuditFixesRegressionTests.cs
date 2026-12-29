using System.IO.Compression;
using System.Text.Json;
using HQcdma.Communication;
using HQcdma.Configuration;
using HQcdma.Core;
using HQcdma.Database;
using HQcdma.Logging;
using HQcdma.Protocols;
using HQcdma.Security;
using Xunit;

namespace HQcdma.UnitTests;

public class AuditFixesRegressionTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hqcdma-audit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    // 1. StructuredLogger.RedactSensitive — plain, JSON, single-quoted, double-quoted, escaped quotes, Bearer
    [Theory]
    [InlineData("{\"password\": \"mySecret123\", \"token\": \"tok_abc\"}", new[] { "mySecret123", "tok_abc" })]
    [InlineData("token='xyz999' pwd=\"p4ss\"", new[] { "xyz999", "p4ss" })]
    [InlineData("password=plainValue123 api_key=key_987", new[] { "plainValue123", "key_987" })]
    [InlineData("{\"secret\": \"a\\\"b\\\"c\"}", new[] { "a\\\"b\\\"c" })]
    [InlineData("Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.payload.sig", new[] { "eyJhbGciOiJIUzI1NiJ9" })]
    public void StructuredLogger_RedactSensitive_HandlesJsonQuotedAndPlainSecrets(string input, string[] forbidden)
    {
        var redacted = StructuredLogger.RedactSensitive(input);
        foreach (var secret in forbidden)
            Assert.DoesNotContain(secret, redacted);
        Assert.Contains("[REDACTED]", redacted);
    }

    [Fact]
    public void StructuredLogger_WritesStringEnumAndFlushesAsync()
    {
        var dir = TempDir();
        try
        {
            using (var logger = new StructuredLogger(dir))
            {
                logger.Warn("Audit", "Check enum serialization");
                Assert.True(logger.Flush(TimeSpan.FromSeconds(3)));
                Assert.Null(logger.LastWriteError);
            }

            var logFile = Assert.Single(Directory.GetFiles(dir, "hqcdma-*.jsonl"));
            var line = File.ReadAllText(logFile);
            Assert.Contains("\"Level\":\"Warning\"", line);
        }
        finally { Directory.Delete(dir, true); }
    }

    // 2. DeviceProfileStore quarantines corrupt JSON & logs warning without silent overwrite
    [Fact]
    public void DeviceProfileStore_QuarantinesCorruptJsonAndLogsWarning()
    {
        var dir = TempDir();
        try
        {
            var profileFile = Path.Combine(dir, "device_profiles.json");
            File.WriteAllText(profileFile, "{corrupt json 12345");

            using var logger = new StructuredLogger();
            var store = new DeviceProfileStore(dir, logger);
            Assert.Empty(store.GetAll());
            Assert.Contains(Directory.GetFiles(dir), f => f.Contains(".corrupt."));
            Assert.Contains(logger.GetEntries(), e => e.Level == LogLevel.Warning && e.Message.Contains("quarantined", StringComparison.OrdinalIgnoreCase));

            var upsert = store.Upsert(new DeviceProfile("DEV2", "New Phone", "Test", "M2", "USB", DateTimeOffset.UtcNow));
            Assert.True(upsert.IsSuccess);
            Assert.Single(store.GetAll());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void RawJsonEnvelope_VerifiesUnchangedPayloadEvenWithFutureExtraFields()
    {
        var dir = TempDir();
        try
        {
            using var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            var backup = Path.Combine(dir, "backup.json");
            cfg.Save(ConfigurationManager.CreateDefaults(dir));
            Assert.True(cfg.CreateBackup(backup).IsSuccess);

            // Simulate a future schema property inside Settings whose SHA-256 matches the raw JSON text.
            var origJson = File.ReadAllText(backup);
            using var doc = JsonDocument.Parse(origJson);
            var rawSettings = doc.RootElement.GetProperty("Settings").GetRawText();
            var extendedSettings = rawSettings[..rawSettings.LastIndexOf('}')] + ", \"FutureField\": \"abc\" }";
            var newHash = IntegrityService.ComputeStringSha256Hex(extendedSettings);
            var updatedBackup = $$"""
            {
              "SchemaVersion": 1,
              "Sha256": "{{newHash}}",
              "CreatedAtUtc": "2026-12-29T00:00:00+00:00",
              "Settings": {{extendedSettings}}
            }
            """;
            File.WriteAllText(backup, updatedBackup);

            Assert.True(cfg.RestoreBackup(backup).IsSuccess);
        }
        finally { Directory.Delete(dir, true); }
    }

    // 3. AdbProtocolParser null stderr, false-positive traps, multiple devices, and modes
    [Fact]
    public void AdbProtocolParser_HandlesNullStderrFalsePositivesAndAllModes()
    {
        var parser = new AdbProtocolParser();

        // Null stderr must not throw NullReferenceException
        Assert.Equal(DeviceConnectionState.Disconnected, parser.ParseGetStateOutput(1, "", null));
        Assert.Equal(DeviceConnectionState.Connected, parser.ParseGetStateOutput(0, "device\n", null));

        // Failure with "Success.apk" in path must NEVER report success!
        var fakeSuccess = parser.ParseInstallResult(0, "Failure [INSTALL_FAILED_ABORTED]: /tmp/Success.apk", "");
        Assert.False(fakeSuccess.IsSuccess);
        Assert.Equal("INSTALL_FAILED", fakeSuccess.Error!.Code);

        // Filename containing "unauthorized_app.apk" must NEVER report DEVICE_UNAUTHORIZED!
        var fakeUnauth = parser.ParseInstallResult(1, "", "Failure: /tmp/unauthorized_app.apk not valid");
        Assert.False(fakeUnauth.IsSuccess);
        Assert.NotEqual("DEVICE_UNAUTHORIZED", fakeUnauth.Error!.Code);

        // Multiple devices error
        var multi = parser.ParseInstallResult(1, "", "adb: error: more than one device/emulator");
        Assert.False(multi.IsSuccess);
        Assert.Equal("MULTIPLE_DEVICES", multi.Error!.Code);

        // Real anchored success
        var realOk = parser.ParseInstallResult(0, "Performing Streamed Install\nSuccess\n", "");
        Assert.True(realOk.IsSuccess);

        // Extended ADB modes
        const string modesOutput = """
            List of devices attached
            REC1	recovery
            SDL1	sideload
            BLD1	bootloader
            AUT1	authorizing
            NPERM1	no permissions
            RSC1	rescue
            """;
        var parsed = parser.ParseDevicesOutput(modesOutput);
        Assert.Equal(DeviceConnectionState.Recovery, parsed.Single(d => d.Id == "REC1").State);
        Assert.Equal(DeviceConnectionState.Sideload, parsed.Single(d => d.Id == "SDL1").State);
        Assert.Equal(DeviceConnectionState.Bootloader, parsed.Single(d => d.Id == "BLD1").State);
        Assert.Equal(DeviceConnectionState.Authorizing, parsed.Single(d => d.Id == "AUT1").State);
        Assert.Equal(DeviceConnectionState.NoPermissions, parsed.Single(d => d.Id == "NPERM1").State);
        Assert.Equal(DeviceConnectionState.Rescue, parsed.Single(d => d.Id == "RSC1").State);
    }

    // 4. InputValidator: rejects COM0, accepts COM1-COM9999, accepts IPv6 ADB endpoints
    [Theory]
    [InlineData("COM0", false)]
    [InlineData("COM1", true)]
    [InlineData("COM12", true)]
    [InlineData("COM9999", true)]
    [InlineData("COM10000", false)]
    public void InputValidator_ValidatesComPortNumbers(string port, bool expected)
    {
        Assert.Equal(expected, InputValidator.ValidateSerialPortName(port).IsSuccess);
    }

    [Theory]
    [InlineData("[fe80::1]:5555", true)]
    [InlineData("[::1]:5555", true)]
    [InlineData("192.168.1.50:5555", true)]
    [InlineData("-exec", false)]
    public void InputValidator_ValidatesIpv6AdbEndpointsAndRejectsFlags(string serial, bool expected)
    {
        Assert.Equal(expected, InputValidator.ValidateDeviceSerial(serial).IsSuccess);
    }

    // 5. ConfigurationManager.AddRecentProject rejects non-.hqproj & Save doesn't mutate caller
    [Fact]
    public void ConfigManager_RejectsNonHqprojRecentAndDoesNotMutateCallerOnSave()
    {
        var dir = TempDir();
        try
        {
            using var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            cfg.Load();

            var bad = cfg.AddRecentProject(Path.Combine(dir, "notes.txt"));
            Assert.False(bad.IsSuccess);
            Assert.Equal("PROJ_EXTENSION", bad.Error!.Code);
            Assert.Empty(cfg.Current.RecentProjects);

            // Caller mutation test: failed Save leaves caller's object untouched
            var caller = ConfigurationManager.CreateDefaults(dir);
            caller.SchemaVersion = 99;
            caller.CommandTimeoutSeconds = 1; // invalid
            var originalStamp = caller.LastUpdatedUtc;
            Assert.False(cfg.Save(caller).IsSuccess);
            Assert.Equal(99, caller.SchemaVersion);
            Assert.Equal(originalStamp, caller.LastUpdatedUtc);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ConfigManager_LoadPersistsNormalizedSettingsToDisk()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "settings.json"), $$"""
            {
              "SchemaVersion": 1,
              "CommandTimeoutSeconds": 9999,
              "DownloadsDirectory": "{{dir.Replace("\\", "\\\\")}}"
            }
            """);

            using var logger = new StructuredLogger();
            var cfg = new ConfigurationManager(dir, logger);
            var load = cfg.Load();
            Assert.True(load.IsSuccess);
            Assert.Equal(300, load.Value!.CommandTimeoutSeconds);

            var persisted = File.ReadAllText(cfg.ConfigPath);
            Assert.Contains("300", persisted);
            Assert.DoesNotContain("9999", persisted);
        }
        finally { Directory.Delete(dir, true); }
    }

    // 6. ProjectFileFormat rejects FormatVersion=0 and invalid SelectedTab
    [Fact]
    public void ProjectFormat_RejectsVersionZeroAndInvalidTabAndInvalidBaud()
    {
        var doc = ProjectFileFormat.CreateNew("Valid");
        Assert.Equal("PROJ_INVALID_VERSION", ProjectFileFormat.ValidateAndNormalize(doc with { FormatVersion = 0 }).Error!.Code);
        Assert.Equal("PROJ_INVALID_TAB", ProjectFileFormat.ValidateAndNormalize(doc with { SelectedTab = "INVALID_TAB" }).Error!.Code);
        Assert.Equal("PROJ_INVALID_BAUD", ProjectFileFormat.ValidateAndNormalize(doc with { BaudRate = 12345 }).Error!.Code);
    }

    // 7. DownloadsMaintenanceWorkflow separates Hashed vs Verified and skips hashing .tmp/.partial
    [Fact]
    public async Task DownloadsMaintenance_ReportsVerifiedZeroWithoutManifestAndSkipsTempHash()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "random.bin"), "hello");
            File.WriteAllText(Path.Combine(dir, "active.tmp"), "in-progress");

            var wf = new DownloadsMaintenanceWorkflow();
            var res = await wf.RunAsync(dir, expectedSha256ByFileName: null, removeCorruptOrEmpty: false);
            Assert.True(res.IsSuccess);
            Assert.Equal(2, res.Value!.Checked);
            Assert.Equal(1, res.Value.Hashed);
            Assert.Equal(0, res.Value.Verified);
            var tmpItem = res.Value.Items.Single(i => i.FilePath.EndsWith("active.tmp"));
            Assert.Equal(string.Empty, tmpItem.Sha256);
        }
        finally { Directory.Delete(dir, true); }
    }

    // 8. UsbDeviceScanner detects WPD/MTP Honor/Huawei VID_339B&PID_107F and emits ADB hint
    [Fact]
    public void UsbDeviceScanner_DetectsWpdPhoneFiltersNoiseAndEmitsAdbHint()
    {
        const string pnpJson = """
        [
          {"FriendlyName":"USB Root Hub (USB 3.0)","InstanceId":"USB\\ROOT_HUB30\\4&123","Status":"OK","Class":"USB","Manufacturer":"Microsoft"},
          {"FriendlyName":"Honor Phone (MTP)","InstanceId":"USB\\VID_339B&PID_107F\\MI_00","Status":"OK","Class":"WPD","Manufacturer":"Huawei"}
        ]
        """;
        var parsed = UsbDeviceScanner.ParseWindowsPnpJson(pnpJson);
        var phone = Assert.Single(parsed);
        Assert.Equal("339B:107F", phone.VidPid);
        Assert.Equal("WPD", phone.PnpClass);
        Assert.Equal(DeviceConnectionState.Detected, phone.State);

        var hints = UsbDeviceScanner.BuildScanHints(parsed);
        var hint = Assert.Single(hints);
        Assert.Contains("USB Debugging", hint);
        Assert.Contains("339B:107F", hint);
    }

    [Fact]
    public void SerialDiagnostics_HasAtTerminatorDetectsStandardEndings()
    {
        Assert.True(SerialDiagnosticsService.HasAtTerminator("Quectel\r\nOK\r\n"));
        Assert.True(SerialDiagnosticsService.HasAtTerminator("+CME ERROR: 10\r\n"));
        Assert.False(SerialDiagnosticsService.HasAtTerminator("Partial line"));
    }

    [Fact]
    public void PathSafety_HandlesInvalidPathCharsWithoutThrowing()
    {
        var dir = TempDir();
        try
        {
            var res = PathSafety.ResolveSafeChildPath(dir, "bad\0name.txt");
            Assert.False(res.IsSuccess);
            Assert.Equal("INVALID_ENTRY_PATH", res.Error!.Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ArchiveInspector_CleansUpPartialFilesOnBombLimit()
    {
        var dir = TempDir();
        try
        {
            var zipPath = Path.Combine(dir, "multi.zip");
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                var e1 = z.CreateEntry("first.txt");
                using (var sw = new StreamWriter(e1.Open())) sw.Write(new string('A', 200));
                var e2 = z.CreateEntry("second.txt");
                using (var sw = new StreamWriter(e2.Open())) sw.Write(new string('B', 200));
            }
            var outDir = Path.Combine(dir, "out");
            var res = ArchiveInspector.ExtractZipSafely(zipPath, outDir, maxTotalUncompressedBytes: 300);
            Assert.False(res.IsSuccess);
            Assert.Equal("ZIP_BOMB_LIMIT", res.Error!.Code);
            Assert.False(File.Exists(Path.Combine(outDir, "first.txt")));
            Assert.False(File.Exists(Path.Combine(outDir, "second.txt")));
        }
        finally { Directory.Delete(dir, true); }
    }
}
