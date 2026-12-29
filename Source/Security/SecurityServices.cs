using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HQcdma.Core;

namespace HQcdma.Security;

public static class IntegrityService
{
    public static string ComputeSha256Hex(ReadOnlySpan<byte> data)
    {
        var hash = SHA256.HashData(data);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ComputeStringSha256Hex(string text)
        => ComputeSha256Hex(Encoding.UTF8.GetBytes(text));

    public static async Task<string> ComputeFileSha256HexAsync(string filePath, CancellationToken ct = default)
    {
        await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        var hash = await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool FixedTimeHexEquals(string expectedHex, string actualHex)
    {
        if (string.IsNullOrWhiteSpace(expectedHex) || string.IsNullOrWhiteSpace(actualHex))
            return false;
        var a = Encoding.ASCII.GetBytes(expectedHex.Trim().ToLowerInvariant());
        var b = Encoding.ASCII.GetBytes(actualHex.Trim().ToLowerInvariant());
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }
}

public static class PathSafety
{
    /// <summary>
    /// Ensures a relative entry resolves strictly inside <paramref name="baseDirectory"/> (prevents path traversal and Zip-Slip).
    /// </summary>
    public static OperationResult<string> ResolveSafeChildPath(string baseDirectory, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
            return OperationResult<string>.Fail("INVALID_BASE_PATH", "Base directory cannot be empty.");
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains('\0'))
            return OperationResult<string>.Fail("INVALID_ENTRY_PATH", "Entry path is empty or contains null bytes.");
        if (Path.IsPathRooted(relativePath))
            return OperationResult<string>.Fail("PATH_TRAVERSAL", $"Absolute entry path rejected: {relativePath}");

        string normalizedBase;
        string candidate;
        try
        {
            normalizedBase = Path.GetFullPath(baseDirectory);
            if (!normalizedBase.EndsWith(Path.DirectorySeparatorChar))
                normalizedBase += Path.DirectorySeparatorChar;

            var sanitizedRelative = relativePath.Replace('\\', Path.DirectorySeparatorChar);
            candidate = Path.GetFullPath(Path.Combine(normalizedBase, sanitizedRelative));
        }
        catch (Exception ex)
        {
            return OperationResult<string>.Fail("INVALID_ENTRY_PATH", $"Invalid entry path: {relativePath}", ex.Message, ex);
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (!candidate.StartsWith(normalizedBase, comparison))
            return OperationResult<string>.Fail("PATH_TRAVERSAL", $"Entry escapes target directory: {relativePath}");

        return OperationResult<string>.Ok(candidate);
    }

    public static void AtomicWriteAllText(string targetPath, string contents)
    {
        if (string.IsNullOrWhiteSpace(targetPath) || targetPath.Contains('\0'))
            throw new ArgumentException("Target file path cannot be empty or contain null bytes.", nameof(targetPath));

        var full = Path.GetFullPath(targetPath);
        if (Directory.Exists(full))
            throw new IOException($"Target path is a directory: {full}");

        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = $"{full}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
            {
                sw.Write(contents);
                sw.Flush();
                fs.Flush(true);
            }
            File.Move(tempPath, full, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore cleanup failure */ }
            }
        }
    }
}

public static partial class InputValidator
{
    // Accepts USB serials, IPv4 host:port, and bracketed IPv6 ADB endpoints (e.g. [fe80::1]:5555 or [fe80::1%eth0]:5555).
    // Rejects leading '-' to prevent CLI flag injection.
    [GeneratedRegex(@"^(?:\[[0-9A-Fa-f:%._\-]{2,64}\](?::[1-9]\d{0,4})?|[A-Za-z0-9][A-Za-z0-9._:\-]{0,127})$", RegexOptions.Compiled)]
    private static partial Regex DeviceSerialRegex();

    // Rejects COM0; accepts COM1-COM9999 and POSIX /dev/tty* or /dev/cu*.
    [GeneratedRegex(@"^(COM[1-9]\d{0,3}|/dev/(tty|cu)[A-Za-z0-9._\-]{1,64})$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SerialPortRegex();

    public static OperationResult<string> ValidateApkPath(string? apkPath)
    {
        if (string.IsNullOrWhiteSpace(apkPath) || apkPath.Contains('\0'))
            return OperationResult<string>.Fail("APK_EMPTY", "Select a valid .apk file first.");

        string full;
        try
        {
            full = Path.GetFullPath(apkPath.Trim());
        }
        catch (Exception ex)
        {
            return OperationResult<string>.Fail("APK_INVALID_PATH", "The APK file path is invalid.", ex: ex);
        }

        if (!string.Equals(Path.GetExtension(full), ".apk", StringComparison.OrdinalIgnoreCase))
            return OperationResult<string>.Fail("APK_EXTENSION", "Only .apk files are supported by the APK installer.");

        if (!File.Exists(full))
            return OperationResult<string>.Fail("APK_NOT_FOUND", "The selected APK file does not exist or is inaccessible.");

        var info = new FileInfo(full);
        if (info.Length == 0)
            return OperationResult<string>.Fail("APK_EMPTY_FILE", "The selected APK file is empty.");

        return OperationResult<string>.Ok(full);
    }

    public static OperationResult<string> ValidateDeviceSerial(string? serial)
    {
        if (string.IsNullOrWhiteSpace(serial))
            return OperationResult<string>.Fail("SERIAL_EMPTY", "Device serial cannot be empty.");
        var trimmed = serial.Trim();
        if (!DeviceSerialRegex().IsMatch(trimmed))
            return OperationResult<string>.Fail("SERIAL_INVALID", $"Device serial contains disallowed characters: {trimmed}");
        return OperationResult<string>.Ok(trimmed);
    }

    public static OperationResult<string> ValidateSerialPortName(string? portName)
    {
        if (string.IsNullOrWhiteSpace(portName))
            return OperationResult<string>.Fail("PORT_EMPTY", "Serial port name cannot be empty.");
        var trimmed = portName.Trim();
        if (!SerialPortRegex().IsMatch(trimmed))
            return OperationResult<string>.Fail("PORT_INVALID", $"Invalid serial port identifier: {trimmed}");
        return OperationResult<string>.Ok(trimmed);
    }

    public static OperationResult<string> ValidateDirectoryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\0'))
            return OperationResult<string>.Fail("DIR_EMPTY", "Directory path cannot be empty.");
        try
        {
            var full = Path.GetFullPath(path.Trim());
            return OperationResult<string>.Ok(full);
        }
        catch (Exception ex)
        {
            return OperationResult<string>.Fail("DIR_INVALID", "Directory path is invalid.", ex: ex);
        }
    }
}

public sealed record ArchiveEntryInfo(string FullName, long UncompressedBytes, long CompressedBytes, bool IsDirectory, bool IsPathSafe);

public static class ArchiveInspector
{
    public const int DefaultMaxEntries = 2000;
    public const long DefaultMaxTotalUncompressedBytes = 512L * 1024 * 1024;

    public static OperationResult<IReadOnlyList<ArchiveEntryInfo>> ListZipEntries(string zipPath, int maxEntries = DefaultMaxEntries)
    {
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
            return OperationResult<IReadOnlyList<ArchiveEntryInfo>>.Fail("ZIP_NOT_FOUND", "Archive file was not found.");

        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            if (zip.Entries.Count > maxEntries)
                return OperationResult<IReadOnlyList<ArchiveEntryInfo>>.Fail("ZIP_TOO_MANY_ENTRIES", $"Archive exceeds maximum allowed entry count ({maxEntries}).");

            var list = new List<ArchiveEntryInfo>(zip.Entries.Count);
            var dummyRoot = Path.Combine(Path.GetTempPath(), "hqcdma-check");
            foreach (var entry in zip.Entries)
            {
                var safe = PathSafety.ResolveSafeChildPath(dummyRoot, entry.FullName).IsSuccess;
                var isDir = entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
                list.Add(new ArchiveEntryInfo(entry.FullName, entry.Length, entry.CompressedLength, isDir, safe));
            }
            return OperationResult<IReadOnlyList<ArchiveEntryInfo>>.Ok(list);
        }
        catch (InvalidDataException ex)
        {
            return OperationResult<IReadOnlyList<ArchiveEntryInfo>>.Fail("ZIP_CORRUPT", "The file is not a valid ZIP archive.", ex: ex);
        }
        catch (Exception ex)
        {
            return OperationResult<IReadOnlyList<ArchiveEntryInfo>>.Fail("ZIP_ERROR", "Failed to read archive.", ex: ex);
        }
    }

    public static OperationResult<int> ExtractZipSafely(
        string zipPath,
        string destinationDirectory,
        int maxEntries = DefaultMaxEntries,
        long maxTotalUncompressedBytes = DefaultMaxTotalUncompressedBytes)
    {
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
            return OperationResult<int>.Fail("ZIP_NOT_FOUND", "Archive file was not found.");

        var dirCheck = InputValidator.ValidateDirectoryPath(destinationDirectory);
        if (!dirCheck.IsSuccess)
            return OperationResult<int>.Fail(dirCheck.Error!.Code, dirCheck.Error.Message);

        var destRoot = dirCheck.Value!;
        Directory.CreateDirectory(destRoot);

        var createdFiles = new List<string>();
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            if (zip.Entries.Count > maxEntries)
                return OperationResult<int>.Fail("ZIP_TOO_MANY_ENTRIES", $"Archive exceeds maximum allowed entries ({maxEntries}).");

            long totalDeclared = 0;
            foreach (var entry in zip.Entries)
            {
                var check = PathSafety.ResolveSafeChildPath(destRoot, entry.FullName);
                if (!check.IsSuccess)
                    return OperationResult<int>.Fail("ZIP_SLIP_BLOCKED", $"Unsafe archive entry blocked: {entry.FullName}");
                totalDeclared += Math.Max(0, entry.Length);
                if (totalDeclared > maxTotalUncompressedBytes)
                    return OperationResult<int>.Fail("ZIP_BOMB_LIMIT", "Archive exceeds maximum safe uncompressed size limit.");
            }

            int extracted = 0;
            long written = 0;
            foreach (var entry in zip.Entries)
            {
                var safePath = PathSafety.ResolveSafeChildPath(destRoot, entry.FullName).Value!;
                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                {
                    Directory.CreateDirectory(safePath);
                    continue;
                }

                var parent = Path.GetDirectoryName(safePath);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);

                using var src = entry.Open();
                bool exceeded = false;
                bool existedBefore = File.Exists(safePath);
                using (var dst = new FileStream(safePath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    if (!existedBefore)
                        createdFiles.Add(safePath);
                    var buffer = new byte[81920];
                    int read;
                    while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        written += read;
                        if (written > maxTotalUncompressedBytes)
                        {
                            exceeded = true;
                            break;
                        }
                        dst.Write(buffer, 0, read);
                    }
                }
                if (exceeded)
                {
                    CleanupFiles(createdFiles);
                    return OperationResult<int>.Fail("ZIP_BOMB_LIMIT", "Extracted stream exceeded maximum safe size.");
                }
                extracted++;
            }

            return OperationResult<int>.Ok(extracted);
        }
        catch (InvalidDataException ex)
        {
            CleanupFiles(createdFiles);
            return OperationResult<int>.Fail("ZIP_CORRUPT", "The file is not a valid ZIP archive.", ex: ex);
        }
        catch (Exception ex)
        {
            CleanupFiles(createdFiles);
            return OperationResult<int>.Fail("ZIP_EXTRACT_ERROR", "Failed to extract archive safely.", ex: ex);
        }
    }

    private static void CleanupFiles(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            try { if (File.Exists(p)) File.Delete(p); } catch { /* ignore cleanup failure */ }
        }
    }
}
