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
    public void SettingsService_SavesLoadsAndClampsConcurrencyAndQualities()
    {
        var path = Path.Combine(_tempRoot, "settings.json");
        var svc = new SettingsService(path);
        var unicodeDir = Path.Combine(_tempRoot, "Descargas_Español_ç_ñ");

        svc.Save(new AppSettings
        {
            OutputDirectory = unicodeDir,
            MaxConcurrency = 99,
            VideoQuality = VideoQuality.P1080,
            AudioQuality = AudioQuality.Kbps320
        });
        var loaded = svc.Load();

        Assert.Equal(unicodeDir, loaded.OutputDirectory);
        Assert.Equal(AppSettings.MaxConcurrencyLimit, loaded.MaxConcurrency);
        Assert.Equal(VideoQuality.P1080, loaded.VideoQuality);
        Assert.Equal(AudioQuality.Kbps320, loaded.AudioQuality);
    }

    [Fact]
    public void SettingsService_LegacyV110SettingsWithoutQualityFields_DefaultsToBest()
    {
        var path = Path.Combine(_tempRoot, "legacy_v110.json");
        var unicodeDir = Path.Combine(_tempRoot, "YouTube_Legacy_ñ");
        var legacyJson = JsonSerializer.Serialize(new
        {
            OutputDirectory = unicodeDir,
            MaxConcurrency = 3
        });
        File.WriteAllText(path, legacyJson, Encoding.UTF8);

        var svc = new SettingsService(path);
        var loaded = svc.Load();

        Assert.Equal(unicodeDir, loaded.OutputDirectory);
        Assert.Equal(3, loaded.MaxConcurrency);
        Assert.Equal(VideoQuality.Best, loaded.VideoQuality);
        Assert.Equal(AudioQuality.BestVbr, loaded.AudioQuality);
    }

    [Fact]
    public void SettingsService_InvalidEnumValues_FallsBackToBestWhilePreservingOtherSettings()
    {
        var path = Path.Combine(_tempRoot, "invalid_enum.json");
        var unicodeDir = Path.Combine(_tempRoot, "YouTube_Valid_ñ");
        var json = $$"""
        {
          "OutputDirectory": {{JsonSerializer.Serialize(unicodeDir)}},
          "MaxConcurrency": 4,
          "VideoQuality": "Ultra99K",
          "AudioQuality": 99999
        }
        """;
        File.WriteAllText(path, json, Encoding.UTF8);

        var svc = new SettingsService(path);
        var loaded = svc.Load();

        Assert.Equal(unicodeDir, loaded.OutputDirectory);
        Assert.Equal(4, loaded.MaxConcurrency);
        Assert.Equal(VideoQuality.Best, loaded.VideoQuality);
        Assert.Equal(AudioQuality.BestVbr, loaded.AudioQuality);
    }

    [Fact]
    public void TempDirectoryManager_DeletesOnlyStaleDirectoriesAndPreservesActiveOnes()
    {
        var tmpRoot = Path.Combine(_tempRoot, "tmp_root");
        var staleDir = TempDirectoryManager.CreateTaskTempDirectory(Guid.NewGuid(), tmpRoot);
        var activeDir = TempDirectoryManager.CreateTaskTempDirectory(Guid.NewGuid(), tmpRoot);

        var staleFile = Path.Combine(staleDir, "leftover.part");
        var activeFile = Path.Combine(activeDir, "active.part");
        File.WriteAllText(staleFile, "old");
        File.WriteAllText(activeFile, "active");

        var threeHoursAgo = DateTime.UtcNow.AddHours(-3);
        File.SetLastWriteTimeUtc(staleFile, threeHoursAgo);
        Directory.SetLastWriteTimeUtc(staleDir, threeHoursAgo);

        TempDirectoryManager.CleanupStaleDirectories(tmpRoot, TimeSpan.FromHours(2));

        Assert.False(Directory.Exists(staleDir));
        Assert.True(Directory.Exists(activeDir));
    }

    [Fact]
    public void SettingsService_CorruptJson_FallsBackToDefaults()
    {
        var path = Path.Combine(_tempRoot, "broken.json");
        File.WriteAllText(path, "{ invalid json");
        var svc = new SettingsService(path);

        var loaded = svc.Load();

        Assert.Equal(AppSettings.DefaultConcurrency, loaded.MaxConcurrency);
        Assert.Equal(VideoQuality.Best, loaded.VideoQuality);
        Assert.Equal(AudioQuality.BestVbr, loaded.AudioQuality);
        Assert.False(string.IsNullOrWhiteSpace(loaded.OutputDirectory));
    }

    [Theory]
    [InlineData("2026.12.28", "2026.12.12", 1)]
    [InlineData("2026.12.12", "2026.12.28", -1)]
    [InlineData("2026.12.12", "2026.12.12", 0)]
    [InlineData("2026.12.12.1", "2026.12.12", 1)]
    [InlineData("2026.9.1", "2026.12.1", -1)]
    public void BinaryExtractor_CompareYtDlpVersions_OrdersNumerically(string left, string right, int expectedSign)
    {
        var cmp = BinaryExtractor.CompareYtDlpVersions(left, right);
        Assert.Equal(expectedSign, Math.Sign(cmp));
    }

    [Fact]
    public async Task BinaryExtractor_Case1_MissingBinaries_ExtractsAll()
    {
        var binDir = Path.Combine(_tempRoot, "case1_missing");
        var bundle = CreateTestBundle("2026.12.12", "v1");
        var extractor = CreateExtractor(binDir, bundle, localVersion: "2026.12.12");

        var info = await extractor.EnsureExtractedAsync();

        Assert.True(info.AnyExtracted);
        Assert.Equal(bundle.YtBytes, await File.ReadAllBytesAsync(info.YtDlpPath));
        Assert.Equal(bundle.FfBytes, await File.ReadAllBytesAsync(info.FfmpegPath));
        Assert.Equal(bundle.FpBytes, await File.ReadAllBytesAsync(info.FfprobePath));
        Assert.Equal(bundle.DenoBytes, await File.ReadAllBytesAsync(info.DenoPath));
    }

    [Fact]
    public async Task BinaryExtractor_Case2_CorruptOrZeroByteBinaries_ReExtracts()
    {
        var binDir = Path.Combine(_tempRoot, "case2_corrupt");
        var bundle = CreateTestBundle("2026.12.12", "v1");
        var extractor = CreateExtractor(binDir, bundle, localVersion: "2026.12.12");

        var first = await extractor.EnsureExtractedAsync();
        // Corrupt yt-dlp (0 bytes), ffmpeg and deno (invalid bytes)
        await File.WriteAllBytesAsync(first.YtDlpPath, []);
        await File.WriteAllBytesAsync(first.FfmpegPath, [0x00, 0x01]);
        await File.WriteAllBytesAsync(first.DenoPath, [0xFF]);

        var second = await extractor.EnsureExtractedAsync();

        Assert.True(second.AnyExtracted);
        Assert.Equal(bundle.YtBytes, await File.ReadAllBytesAsync(second.YtDlpPath));
        Assert.Equal(bundle.FfBytes, await File.ReadAllBytesAsync(second.FfmpegPath));
        Assert.Equal(bundle.DenoBytes, await File.ReadAllBytesAsync(second.DenoPath));
    }

    [Fact]
    public async Task BinaryExtractor_Case3_LocalNewerThanEmbedded_PreservesLocalYtDlp()
    {
        var binDir = Path.Combine(_tempRoot, "case3_local_newer");
        var v1Bundle = CreateTestBundle("2026.12.12", "v1");
        var extractorV1 = CreateExtractor(binDir, v1Bundle, localVersion: "2026.12.12");
        var first = await extractorV1.EnsureExtractedAsync();

        // Simulate user updating local yt-dlp via `yt-dlp -U` to 2026.12.25
        var userUpdatedYt = CreateFakePePayload("yt-dlp-user-2026.12.25");
        await File.WriteAllBytesAsync(first.YtDlpPath, userUpdatedYt);

        // Even when a new VideoDw build ships with embedded 2026.12.20 (older than local 2026.12.25), preserve local!
        var v2Bundle = CreateTestBundle("2026.12.20", "v2");
        var extractorV2 = CreateExtractor(binDir, v2Bundle, localVersion: "2026.12.25");
        var second = await extractorV2.EnsureExtractedAsync();

        Assert.Equal(userUpdatedYt, await File.ReadAllBytesAsync(second.YtDlpPath));
    }

    [Fact]
    public async Task BinaryExtractor_Case4_EmbeddedNewerThanLocal_UpgradesLocalYtDlp()
    {
        var binDir = Path.Combine(_tempRoot, "case4_embedded_newer");
        var v1Bundle = CreateTestBundle("2026.10.01", "v1");
        var extractorV1 = CreateExtractor(binDir, v1Bundle, localVersion: "2026.10.01");
        var first = await extractorV1.EnsureExtractedAsync();

        // Simulate user previously updated to 2026.11.01
        var oldUserUpdatedYt = CreateFakePePayload("yt-dlp-user-2026.11.01");
        await File.WriteAllBytesAsync(first.YtDlpPath, oldUserUpdatedYt);

        // Now user installs a newer VideoDw shipping embedded 2026.12.28 -> MUST upgrade!
        var v2Bundle = CreateTestBundle("2026.12.28", "v2");
        var extractorV2 = CreateExtractor(binDir, v2Bundle, localVersion: "2026.11.01");
        var second = await extractorV2.EnsureExtractedAsync();

        Assert.True(second.AnyExtracted);
        Assert.Equal(v2Bundle.YtBytes, await File.ReadAllBytesAsync(second.YtDlpPath));
    }

    private static BinaryExtractor CreateExtractor(string binDir, TestBundle bundle, string localVersion) =>
        new(
            name => bundle.Resources.TryGetValue(name, out var data) ? new MemoryStream(data) : null,
            binDir,
            minYtDlpValidBytes: 16,
            localVersionProvider: (_, _) => Task.FromResult<string?>(localVersion));

    private static TestBundle CreateTestBundle(string ytVersion, string tag)
    {
        var ytBytes = CreateFakePePayload($"yt-dlp-{tag}-{ytVersion}");
        var ffBytes = CreateFakePePayload($"ffmpeg-{tag}");
        var fpBytes = CreateFakePePayload($"ffprobe-{tag}");
        var denoBytes = CreateFakePePayload($"deno-{tag}");

        var manifest = new BinariesManifest
        {
            GeneratedUtc = DateTime.UtcNow.ToString("O"),
            Tools =
            [
                new EmbeddedBinaryEntry
                {
                    FileName = "yt-dlp.exe",
                    ResourceName = "res.yt-dlp.exe.gz",
                    Compression = "gzip",
                    Version = ytVersion,
                    Sha256 = Sha256Hex(ytBytes),
                    UncompressedBytes = ytBytes.Length
                },
                new EmbeddedBinaryEntry
                {
                    FileName = "ffmpeg.exe",
                    ResourceName = "res.ffmpeg.exe.gz",
                    Compression = "gzip",
                    Version = "ffmpeg-test",
                    Sha256 = Sha256Hex(ffBytes),
                    UncompressedBytes = ffBytes.Length
                },
                new EmbeddedBinaryEntry
                {
                    FileName = "ffprobe.exe",
                    ResourceName = "res.ffprobe.exe.gz",
                    Compression = "gzip",
                    Version = "ffprobe-test",
                    Sha256 = Sha256Hex(fpBytes),
                    UncompressedBytes = fpBytes.Length
                },
                new EmbeddedBinaryEntry
                {
                    FileName = "deno.exe",
                    ResourceName = "res.deno.exe.gz",
                    Compression = "gzip",
                    Version = "deno 2.9.10",
                    Sha256 = Sha256Hex(denoBytes),
                    UncompressedBytes = denoBytes.Length
                }
            ]
        };

        var resources = new Dictionary<string, byte[]>
        {
            [BinaryExtractor.DefaultManifestResourceName] = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest)),
            ["res.yt-dlp.exe.gz"] = GZip(ytBytes),
            ["res.ffmpeg.exe.gz"] = GZip(ffBytes),
            ["res.ffprobe.exe.gz"] = GZip(fpBytes),
            ["res.deno.exe.gz"] = GZip(denoBytes)
        };

        return new TestBundle(ytBytes, ffBytes, fpBytes, denoBytes, resources);
    }

    private sealed record TestBundle(
        byte[] YtBytes,
        byte[] FfBytes,
        byte[] FpBytes,
        byte[] DenoBytes,
        Dictionary<string, byte[]> Resources);

    private static byte[] CreateFakePePayload(string tag) =>
        Encoding.UTF8.GetBytes("MZ" + tag + new string('X', 32));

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
