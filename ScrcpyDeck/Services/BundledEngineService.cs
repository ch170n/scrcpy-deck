using System.Buffers;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using ScrcpyDeck.UI;
using ScrcpyDeck.UI.Controls;

namespace ScrcpyDeck.Services;

public sealed record LicenseDocumentSection(string Heading, string Content, bool IsMarkdown);

/// <summary>
/// Manages the built-in official scrcpy v5.1 + scrcpy-server + adb runtime (packed as Solid Brotli Q11)
/// and embedded open-source license documents bundled directly inside ScrcpyDeck.exe.
/// </summary>
public static class BundledEngineService
{
    public const string BundledVersionTag = "v5.1";
    private const string ResourceLogicalName = "ScrcpyDeck.Assets.scrcpy-runtime.pak";

    private const string ArchiveMagic = "SDECKPAK";
    private const int ArchiveVersion = 1;
    private const int MaxArchiveEntries = 64;
    private const long MaxArchiveEntryBytes = 64L * 1024 * 1024;

    public const string NoticesResourceName = "ScrcpyDeck.Licenses.THIRD_PARTY_NOTICES.md";
    public const string ApacheLicenseResourceName = "ScrcpyDeck.Licenses.Apache-2.0.txt";
    public const string Lgpl21LicenseResourceName = "ScrcpyDeck.Licenses.LGPL-2.1.txt";
    public const string ZlibLicenseResourceName = "ScrcpyDeck.Licenses.zlib.txt";
    public const string Bsd2ClauseLicenseResourceName = "ScrcpyDeck.Licenses.BSD-2-Clause.txt";

    private static readonly (string ResourceName, string RelativePath)[] ExtractedLicenseFiles =
    [
        (NoticesResourceName, "THIRD_PARTY_NOTICES.md"),
        (ApacheLicenseResourceName, Path.Combine("LICENSES", "Apache-2.0.txt")),
        (Lgpl21LicenseResourceName, Path.Combine("LICENSES", "LGPL-2.1.txt")),
        (ZlibLicenseResourceName, Path.Combine("LICENSES", "zlib.txt")),
        (Bsd2ClauseLicenseResourceName, Path.Combine("LICENSES", "BSD-2-Clause.txt"))
    ];

    /// <summary>
    /// Expected SHA-256 digests for core Apache-2.0 runtime executables and ADB bridge DLLs.
    /// Verified against tampered or corrupted copies in LocalApplicationData before launch.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> CoreBinarySha256 =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["scrcpy.exe"] = "2d5262cff7b7848f31e42d01538de358743339ab502657aeb96213aaa9b833ce",
            ["scrcpy-server"] = "7adb82c9634e015df3b34d7eef44a2a0fde4cd2a5d302a886e438e47f15c1739",
            ["adb.exe"] = "850de62ff164027a78f23f4ff3e38b1c0b697d84b3271e72f27c345aac02bb5a",
            ["AdbWinApi.dll"] = "440711d973a1bec0aa50ba6cc9092c6b20fcc9cabbd96774630ef1eaa3f93e9f",
            ["AdbWinUsbApi.dll"] = "fbdd4b8e9646df7c8bfbefae742727feb0ec23a364c33885de62dab86af902a5"
        };

    /// <summary>
    /// LGPL v2.1 shared libraries that users are explicitly allowed to replace with custom builds.
    /// Existing files with these names are preserved across re-extractions regardless of size.
    /// </summary>
    internal static readonly IReadOnlySet<string> ReplaceableLgplDlls =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "avcodec-63.dll",
            "avformat-63.dll",
            "avutil-61.dll",
            "swresample-7.dll",
            "libusb-1.0.dll"
        };

    private static readonly object ExtractLock = new();
    private static volatile bool _coreIntegrityVerifiedThisSession;

    public static string EngineDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ScrcpyDeck",
        "runtime",
        BundledVersionTag);

    public static string LicensesDirectory => Path.Combine(EngineDirectory, "LICENSES");
    public static string ScrcpyExePath => Path.Combine(EngineDirectory, "scrcpy.exe");
    public static string AdbExePath => Path.Combine(EngineDirectory, "adb.exe");
    public static string ServerPath => Path.Combine(EngineDirectory, "scrcpy-server");

    private static bool IsRuntimeBinariesReady =>
        File.Exists(Path.Combine(EngineDirectory, ".ready")) &&
        File.Exists(ScrcpyExePath) &&
        File.Exists(AdbExePath) &&
        File.Exists(ServerPath);

    private static bool AreLicenseFilesReady =>
        ExtractedLicenseFiles.All(item => File.Exists(Path.Combine(EngineDirectory, item.RelativePath)));

    public static bool IsReady => IsRuntimeBinariesReady && AreLicenseFilesReady && _coreIntegrityVerifiedThisSession;

    public static bool EnsureExtracted(out string? error)
    {
        error = null;
        if (IsReady)
        {
            return true;
        }

        lock (ExtractLock)
        {
            if (IsReady)
            {
                return true;
            }

            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                Directory.CreateDirectory(EngineDirectory);

                bool coreHealthy = IsRuntimeBinariesReady && VerifyCoreBinariesIntegrity(EngineDirectory);
                if (!coreHealthy)
                {
                    using Stream? stream = asm.GetManifestResourceStream(ResourceLogicalName);
                    if (stream is null)
                    {
                        error = LocalizationManager.Tr(
                            "Bundled scrcpy engine resource was not found inside the application.",
                            "Resource engine scrcpy bawaan tidak ditemukan di dalam aplikasi.");
                        return false;
                    }

                    UnpackSolidArchive(stream, EngineDirectory, CoreBinarySha256);
                    if (!VerifyCoreBinariesIntegrity(EngineDirectory))
                    {
                        error = LocalizationManager.Tr(
                            "Bundled scrcpy runtime failed SHA-256 integrity verification.",
                            "Runtime bawaan scrcpy gagal lolos verifikasi integritas SHA-256.");
                        return false;
                    }

                    File.WriteAllText(Path.Combine(EngineDirectory, ".ready"), BundledVersionTag);
                }

                _coreIntegrityVerifiedThisSession = true;
                ExtractLicenseFiles(asm);
                return IsReady;
            }
            catch (Exception ex)
            {
                error = LocalizationManager.Tr(
                    $"Failed to prepare the bundled scrcpy runtime: {ex.Message}",
                    $"Gagal menyiapkan runtime internal scrcpy: {ex.Message}");
                return false;
            }
        }
    }

    internal static bool VerifyCoreBinariesIntegrity(
        string directory,
        IReadOnlyDictionary<string, string>? expectedHashes = null)
    {
        IReadOnlyDictionary<string, string> hashes = expectedHashes ?? CoreBinarySha256;
        foreach (var (fileName, expectedHex) in hashes)
        {
            string fullPath = Path.Combine(directory, fileName);
            if (!File.Exists(fullPath))
            {
                return false;
            }

            try
            {
                string actualHex = ComputeFileSha256Hex(fullPath);
                if (!string.Equals(actualHex, expectedHex, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }

        return true;
    }

    internal static string ComputeFileSha256Hex(string filePath)
    {
        using FileStream fs = File.OpenRead(filePath);
        byte[] hash = SHA256.HashData(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    internal static void UnpackSolidArchive(
        Stream compressedStream,
        string destinationDirectory,
        IReadOnlyDictionary<string, string>? verifiedCoreHashes = null)
    {
        string normalizedRoot = Path.GetFullPath(destinationDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(normalizedRoot);

        using var brotli = new BrotliStream(compressedStream, CompressionMode.Decompress, leaveOpen: true);
        using var reader = new BinaryReader(brotli, Encoding.UTF8, leaveOpen: true);

        byte[] magicBytes = reader.ReadBytes(ArchiveMagic.Length);
        if (magicBytes.Length != ArchiveMagic.Length ||
            !string.Equals(Encoding.ASCII.GetString(magicBytes), ArchiveMagic, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Invalid bundled runtime archive header.");
        }

        int version = reader.ReadInt32();
        int entryCount = reader.ReadInt32();
        if (version != ArchiveVersion || entryCount is < 1 or > MaxArchiveEntries)
        {
            throw new InvalidDataException($"Unsupported bundled runtime archive metadata (v{version}, entries={entryCount}).");
        }

        char[] invalidChars = Path.GetInvalidFileNameChars();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            for (int i = 0; i < entryCount; i++)
            {
                string fileName = reader.ReadString();
                long length = reader.ReadInt64();

                if (string.IsNullOrWhiteSpace(fileName) ||
                    fileName.Contains('/') ||
                    fileName.Contains('\\') ||
                    fileName.Contains("..", StringComparison.Ordinal) ||
                    fileName.IndexOfAny(invalidChars) >= 0)
                {
                    throw new InvalidDataException($"Unsafe runtime archive entry name '{fileName}'.");
                }

                if (length is < 0 or > MaxArchiveEntryBytes)
                {
                    throw new InvalidDataException($"Invalid entry length ({length}) for '{fileName}'.");
                }

                string destPath = Path.GetFullPath(Path.Combine(normalizedRoot, fileName));
                if (!destPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Blocked path traversal attempt for '{fileName}'.");
                }

                bool preserveExisting = false;
                if (File.Exists(destPath))
                {
                    if (ReplaceableLgplDlls.Contains(fileName))
                    {
                        // Always preserve user-supplied LGPL v2.1 libraries regardless of file size
                        preserveExisting = true;
                    }
                    else if (verifiedCoreHashes is not null && verifiedCoreHashes.TryGetValue(fileName, out string? expectedSha))
                    {
                        try
                        {
                            preserveExisting = string.Equals(ComputeFileSha256Hex(destPath), expectedSha, StringComparison.OrdinalIgnoreCase);
                        }
                        catch
                        {
                            preserveExisting = false;
                        }
                    }
                    else
                    {
                        try
                        {
                            preserveExisting = new FileInfo(destPath).Length == length;
                        }
                        catch
                        {
                            preserveExisting = false;
                        }
                    }
                }

                if (preserveExisting)
                {
                    DrainExactBytes(brotli, length, buffer);
                }
                else
                {
                    string tempPath = destPath + ".extract.tmp";
                    using (var outStream = File.Create(tempPath))
                    {
                        CopyExactBytes(brotli, outStream, length, buffer);
                    }
                    File.Move(tempPath, destPath, overwrite: true);
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static void DrainExactBytes(Stream source, long byteCount, byte[] buffer)
    {
        long remaining = byteCount;
        while (remaining > 0)
        {
            int toRead = (int)Math.Min(buffer.Length, remaining);
            int read = source.Read(buffer, 0, toRead);
            if (read <= 0)
            {
                throw new EndOfStreamException("Unexpected end of solid runtime archive while skipping existing entry.");
            }
            remaining -= read;
        }
    }

    private static void CopyExactBytes(Stream source, Stream destination, long byteCount, byte[] buffer)
    {
        long remaining = byteCount;
        while (remaining > 0)
        {
            int toRead = (int)Math.Min(buffer.Length, remaining);
            int read = source.Read(buffer, 0, toRead);
            if (read <= 0)
            {
                throw new EndOfStreamException("Unexpected end of solid runtime archive while extracting entry.");
            }
            destination.Write(buffer, 0, read);
            remaining -= read;
        }
    }

    public static string? ReadEmbeddedResourceText(string logicalName)
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        using Stream? stream = asm.GetManifestResourceStream(logicalName);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    public static IReadOnlyList<LicenseDocumentSection> GetLicenseDocumentSections()
    {
        var specs = new (string Heading, string ResourceName, bool IsMarkdown)[]
        {
            ("Third-Party Notices & LGPL Compliance", NoticesResourceName, true),
            ("Apache License 2.0 (ScrcpyDeck, scrcpy, Android Platform-Tools)", ApacheLicenseResourceName, false),
            ("GNU Lesser General Public License v2.1 (FFmpeg, libusb)", Lgpl21LicenseResourceName, false),
            ("zlib License (SDL3, zlib)", ZlibLicenseResourceName, false),
            ("BSD 2-Clause License (dav1d)", Bsd2ClauseLicenseResourceName, false)
        };

        var result = new List<LicenseDocumentSection>(specs.Length);
        foreach (var (heading, resourceName, isMarkdown) in specs)
        {
            string? content = ReadEmbeddedResourceText(resourceName);
            string normalized = string.IsNullOrWhiteSpace(content)
                ? $"Embedded resource '{resourceName}' was not found."
                : content.Replace("\f", "\n").Replace("\r\n", "\n").Trim();

            result.Add(new LicenseDocumentSection(heading, normalized, isMarkdown));
        }

        return result;
    }

    public static string GetFullLicensesDocumentText()
    {
        IReadOnlyList<LicenseDocumentSection> sections = GetLicenseDocumentSections();
        var sb = new StringBuilder(48 * 1024);

        for (int i = 0; i < sections.Count; i++)
        {
            if (i > 0)
            {
                sb.AppendLine();
                sb.AppendLine();
                sb.AppendLine(sections[i].Heading);
                sb.AppendLine();
            }

            string body = sections[i].IsMarkdown
                ? LicenseDocumentBuilder.ConvertMarkdownToPlainText(sections[i].Content)
                : sections[i].Content.Replace("\n", Environment.NewLine);
            sb.AppendLine(body);
        }

        return sb.ToString().TrimEnd();
    }

    private static void ExtractLicenseFiles(Assembly asm)
    {
        Directory.CreateDirectory(LicensesDirectory);

        foreach (var (resourceName, relativePath) in ExtractedLicenseFiles)
        {
            string destPath = Path.Combine(EngineDirectory, relativePath);
            if (File.Exists(destPath))
            {
                continue;
            }

            using Stream? stream = asm.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                continue;
            }

            string? parentDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            using FileStream fileStream = File.Create(destPath);
            stream.CopyTo(fileStream);
        }
    }
}
