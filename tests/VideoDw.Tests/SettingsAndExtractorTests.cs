using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VideoDw.Core.Models;
using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class SettingsAndExtractorTests : IDisposable
{
    private readonly string _tempRoot;

    public SettingsAndExtractorTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"videodw_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void SettingsService_SavesLoadsAndClampsConcurrency()
    {
        var path = Path.Combine(_tempRoot, "settings.json");
        var svc = new SettingsService(path);
        var unicodeDir = Path.Combine(_tempRoot, "Descargas_Español_ç_ñ");

        svc.Save(new AppSettings { OutputDirectory = unicodeDir, MaxConcurrency = 99 });
        var loaded = svc.Load();

        Assert.Equal(unicodeDir, loaded.OutputDirectory);
        Assert.Equal(AppSettings.MaxConcurrencyLimit, loaded.MaxConcurrency);
    }

    [Fact]
    public void SettingsService_CorruptJson_FallsBackToDefaults()
    {
        var path = Path.Combine(_tempRoot, "broken.json");
        File.WriteAllText(path, "{ invalid json");
        var svc = new SettingsService(path);

        var loaded = svc.Load();

        Assert.Equal(AppSettings.DefaultConcurrency, loaded.MaxConcurrency);
        Assert.False(string.IsNullOrWhiteSpace(loaded.OutputDirectory));
    }

    [Fact]
    public async Task BinaryExtractor_ExtractsVerifiesAndPreservesUserUpdatedYtDlp()
    {
        var binDir = Path.Combine(_tempRoot, "bin");
        var ytBytes = CreateFakePePayload("yt-dlp-embedded-v1");
        var ffBytes = CreateFakePePayload("ffmpeg-embedded-v1");
        var fpBytes = CreateFakePePayload("ffprobe-embedded-v1");

        var manifest = new BinariesManifest
        {
            GeneratedUtc = DateTime.UtcNow.ToString("O"),
            Tools =
            [
                new EmbeddedBinaryEntry
                {
                    FileName = "yt-dlp.exe",
                    ResourceName = "res.yt-dlp.exe.gz",
                    Version = "2026.12.12",
                    Sha256 = Sha256Hex(ytBytes),
                    UncompressedBytes = ytBytes.Length
                },
                new EmbeddedBinaryEntry
                {
                    FileName = "ffmpeg.exe",
                    ResourceName = "res.ffmpeg.exe.gz",
                    Version = "ffmpeg-test",
                    Sha256 = Sha256Hex(ffBytes),
                    UncompressedBytes = ffBytes.Length
                },
                new EmbeddedBinaryEntry
                {
                    FileName = "ffprobe.exe",
                    ResourceName = "res.ffprobe.exe.gz",
                    Version = "ffprobe-test",
                    Sha256 = Sha256Hex(fpBytes),
                    UncompressedBytes = fpBytes.Length
                }
            ]
        };

        var resources = new Dictionary<string, byte[]>
        {
            [BinaryExtractor.DefaultManifestResourceName] = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest)),
            ["res.yt-dlp.exe.gz"] = GZip(ytBytes),
            ["res.ffmpeg.exe.gz"] = GZip(ffBytes),
            ["res.ffprobe.exe.gz"] = GZip(fpBytes)
        };

        var extractor = new BinaryExtractor(
            name => resources.TryGetValue(name, out var data) ? new MemoryStream(data) : null,
            binDir,
            minYtDlpValidBytes: 16);

        // First extraction
        var first = await extractor.EnsureExtractedAsync();
        Assert.True(first.AnyExtracted);
        Assert.Equal(ytBytes, await File.ReadAllBytesAsync(first.YtDlpPath));
        Assert.Equal(ffBytes, await File.ReadAllBytesAsync(first.FfmpegPath));
        Assert.Equal(fpBytes, await File.ReadAllBytesAsync(first.FfprobePath));

        // Simulate user updating yt-dlp via `yt-dlp -U`
        var updatedYtBytes = CreateFakePePayload("yt-dlp-user-updated-v2");
        await File.WriteAllBytesAsync(first.YtDlpPath, updatedYtBytes);

        // Simulate ffmpeg corruption
        await File.WriteAllBytesAsync(first.FfmpegPath, [0x00, 0x01]);

        var second = await extractor.EnsureExtractedAsync();
        Assert.True(second.AnyExtracted);
        // User-updated yt-dlp MUST be preserved
        Assert.Equal(updatedYtBytes, await File.ReadAllBytesAsync(second.YtDlpPath));
        // Corrupted ffmpeg MUST be restored
        Assert.Equal(ffBytes, await File.ReadAllBytesAsync(second.FfmpegPath));
    }

    private static byte[] CreateFakePePayload(string tag)
    {
        var payload = Encoding.UTF8.GetBytes("MZ" + tag + new string('X', 32));
        return payload;
    }

    private static string Sha256Hex(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static byte[] GZip(byte[] raw)
    {
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            gz.Write(raw, 0, raw.Length);
        }
        return ms.ToArray();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); } catch { /* ignore */ }
        }
    }
}
