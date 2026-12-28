using VideoDw.Core.Models;
using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class YtDlpArgumentBuilderTests
{
    [Theory]
    [InlineData(AudioQuality.BestVbr, "0", "Máxima")]
    [InlineData(AudioQuality.Kbps320, "320K", "320k")]
    [InlineData(AudioQuality.Kbps192, "192K", "192k")]
    [InlineData(AudioQuality.Kbps128, "128K", "128k")]
    public void BuildArguments_Mp3AllQualities_UsesPathsHomeTempAndRelativeOutputTemplate(
        AudioQuality audioQuality,
        string expectedQualityArg,
        string expectedFilenameTag)
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Música Español_ç_ñ", "Vídeos con espacios");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin_Español_ç");
        var tempDir = Path.Combine(Path.GetTempPath(), "Tmp_Español_ç", "task123");
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp3,
            outDir,
            AudioQuality: audioQuality);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir, tempDir);
        var pathValues = GetOptionValues(args, "--paths");
        var outputTemplate = args[IndexOf(args, "-o") + 1];

        Assert.Contains("--no-playlist", args);
        Assert.Equal("150", args[IndexOf(args, "--trim-filenames") + 1]);
        Assert.Equal("!is_live", args[IndexOf(args, "--match-filter") + 1]);
        Assert.Contains($"home:{outDir}", pathValues);
        Assert.Contains($"temp:{tempDir}", pathValues);
        Assert.False(Path.IsPathRooted(outputTemplate));
        Assert.Equal($"%(title)s [{expectedFilenameTag}].%(ext)s", outputTemplate);
        Assert.Contains("-x", args);
        Assert.Equal("mp3", args[IndexOf(args, "--audio-format") + 1]);
        Assert.Equal(expectedQualityArg, args[IndexOf(args, "--audio-quality") + 1]);
        Assert.Contains("--embed-thumbnail", args);
        Assert.Contains("--add-metadata", args);
        Assert.Equal("utf-8", args[IndexOf(args, "--encoding") + 1]);
        Assert.Equal(binDir, args[IndexOf(args, "--ffmpeg-location") + 1]);
        Assert.Contains("--no-js-runtimes", args);
        Assert.Equal($"deno:{Path.Combine(binDir, "deno.exe")}", args[IndexOf(args, "--js-runtimes") + 1]);
        Assert.Contains("--newline", args);
        Assert.Contains("--progress", args);
        Assert.Contains("--no-simulate", args);
        Assert.DoesNotContain("--download-sections", args);
        Assert.Equal(request.Url, args[^1]);
    }

    [Fact]
    public void BuildArguments_Mp4BestQuality_UsesShortsSafeSortWithH264AacPreference()
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Descargas_MP4");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin");
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp4,
            outDir,
            VideoQuality: VideoQuality.Best);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir);
        var pathValues = GetOptionValues(args, "--paths");
        var outputTemplate = args[IndexOf(args, "-o") + 1];

        Assert.Contains("--no-playlist", args);
        Assert.Equal("150", args[IndexOf(args, "--trim-filenames") + 1]);
        Assert.Equal("!is_live", args[IndexOf(args, "--match-filter") + 1]);
        Assert.Equal(["home:" + outDir], pathValues);
        Assert.Equal("bv*+ba/b", args[IndexOf(args, "-f") + 1]);
        Assert.Equal("res,vcodec:h264,acodec:aac,ext:mp4:m4a", args[IndexOf(args, "-S") + 1]);
        Assert.Equal("mp4", args[IndexOf(args, "--merge-output-format") + 1]);
        Assert.False(Path.IsPathRooted(outputTemplate));
        Assert.Equal("%(title)s [Máxima].%(ext)s", outputTemplate);
        Assert.DoesNotContain("-x", args);
        Assert.DoesNotContain("--download-sections", args);
    }

    [Theory]
    [InlineData(VideoQuality.P2160, 2160, "4K")]
    [InlineData(VideoQuality.P1440, 1440, "1440p")]
    [InlineData(VideoQuality.P1080, 1080, "1080p")]
    [InlineData(VideoQuality.P720, 720, "720p")]
    [InlineData(VideoQuality.P480, 480, "480p")]
    public void BuildArguments_Mp4CappedQualities_UsesShortSideSortForShortsAndWindowsCodecs(
        VideoQuality videoQuality,
        int expectedHeight,
        string expectedFilenameTag)
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Descargas_MP4_Español");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin_ç");
        var tempDir = Path.Combine(Path.GetTempPath(), "Tmp_ç", "job1");
        var request = new DownloadRequest(
            "https://www.youtube.com/shorts/abc123XYZ",
            DownloadFormat.Mp4,
            outDir,
            VideoQuality: videoQuality);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir, tempDir);
        var pathValues = GetOptionValues(args, "--paths");
        var outputTemplate = args[IndexOf(args, "-o") + 1];

        Assert.Equal("bv*+ba/b", args[IndexOf(args, "-f") + 1]);
        Assert.Equal($"res:{expectedHeight},vcodec:h264,acodec:aac,ext:mp4:m4a", args[IndexOf(args, "-S") + 1]);
        Assert.Equal("mp4", args[IndexOf(args, "--merge-output-format") + 1]);
        Assert.Contains($"home:{outDir}", pathValues);
        Assert.Contains($"temp:{tempDir}", pathValues);
        Assert.False(Path.IsPathRooted(outputTemplate));
        Assert.Equal($"%(title)s [{expectedFilenameTag}].%(ext)s", outputTemplate);
        Assert.Contains("--no-js-runtimes", args);
        Assert.Equal($"deno:{Path.Combine(binDir, "deno.exe")}", args[IndexOf(args, "--js-runtimes") + 1]);
    }

    [Fact]
    public void BuildArguments_SameVideoDifferentQualities_ProduceDistinctOutputTemplates()
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Misma_Carpeta");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin");
        const string url = "https://www.youtube.com/watch?v=jNQXAC9IVRw";

        var mp4High = YtDlpArgumentBuilder.BuildArguments(new DownloadRequest(url, DownloadFormat.Mp4, outDir, VideoQuality: VideoQuality.P1080), binDir);
        var mp4Low = YtDlpArgumentBuilder.BuildArguments(new DownloadRequest(url, DownloadFormat.Mp4, outDir, VideoQuality: VideoQuality.P480), binDir);
        var mp3High = YtDlpArgumentBuilder.BuildArguments(new DownloadRequest(url, DownloadFormat.Mp3, outDir, AudioQuality: AudioQuality.Kbps320), binDir);
        var mp3Low = YtDlpArgumentBuilder.BuildArguments(new DownloadRequest(url, DownloadFormat.Mp3, outDir, AudioQuality: AudioQuality.Kbps128), binDir);

        Assert.NotEqual(mp4High[IndexOf(mp4High, "-o") + 1], mp4Low[IndexOf(mp4Low, "-o") + 1]);
        Assert.NotEqual(mp3High[IndexOf(mp3High, "-o") + 1], mp3Low[IndexOf(mp3Low, "-o") + 1]);
    }

    [Theory]
    [InlineData(80, 165, "*01:20-02:45", "01-20_02-45")]
    [InlineData(75, null, "*01:15-inf", "01-15_fin")]
    [InlineData(null, 45, "*00:00-00:45", "00-00_00-45")]
    public void BuildArguments_WithClipRangesAndQuality_AddsSectionKeyframesAndQualitySuffix(
        int? startSec,
        int? endSec,
        string expectedSection,
        string expectedSuffix)
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Recortes_ñ_ç");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin");
        var range = new TimeRange(
            startSec.HasValue ? TimeSpan.FromSeconds(startSec.Value) : null,
            endSec.HasValue ? TimeSpan.FromSeconds(endSec.Value) : null);
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp4,
            outDir,
            range,
            VideoQuality: VideoQuality.P1080);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir);
        var outputTemplate = args[IndexOf(args, "-o") + 1];

        Assert.Equal("bv*+ba/b", args[IndexOf(args, "-f") + 1]);
        Assert.Equal("res:1080,vcodec:h264,acodec:aac,ext:mp4:m4a", args[IndexOf(args, "-S") + 1]);
        Assert.Equal(expectedSection, args[IndexOf(args, "--download-sections") + 1]);
        Assert.Contains("--force-keyframes-at-cuts", args);
        Assert.False(Path.IsPathRooted(outputTemplate));
        Assert.Equal($"%(title)s [{expectedSuffix}] [1080p].%(ext)s", outputTemplate);

        var invalidFileChars = Path.GetInvalidFileNameChars();
        Assert.DoesNotContain(expectedSuffix, c => invalidFileChars.Contains(c));
    }

    [Fact]
    public void BuildArguments_Mp3WithClipAndBitrate_CombinesBothCleanly()
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Recortes_MP3_Español");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin");
        var range = new TimeRange(TimeSpan.FromHours(1) + TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(3),
                                  TimeSpan.FromHours(1) + TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(10));
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp3,
            outDir,
            range,
            AudioQuality: AudioQuality.Kbps320);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir);
        var outputTemplate = args[IndexOf(args, "-o") + 1];

        Assert.Equal("320K", args[IndexOf(args, "--audio-quality") + 1]);
        Assert.Equal("*01:02:03-01:05:10", args[IndexOf(args, "--download-sections") + 1]);
        Assert.Contains("--force-keyframes-at-cuts", args);
        Assert.False(Path.IsPathRooted(outputTemplate));
        Assert.Equal("%(title)s [01-02-03_01-05-10] [320k].%(ext)s", outputTemplate);
    }

    private static List<string> GetOptionValues(IReadOnlyList<string> args, string option)
    {
        var values = new List<string>();
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (args[i] == option)
            {
                values.Add(args[i + 1]);
            }
        }
        return values;
    }

    private static int IndexOf(IReadOnlyList<string> list, string item)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == item)
            {
                return i;
            }
        }
        return -1;
    }
}
