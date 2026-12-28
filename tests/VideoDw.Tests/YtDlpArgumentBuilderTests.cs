using VideoDw.Core.Models;
using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class YtDlpArgumentBuilderTests
{
    [Theory]
    [InlineData(AudioQuality.BestVbr, "0")]
    [InlineData(AudioQuality.Kbps320, "320K")]
    [InlineData(AudioQuality.Kbps192, "192K")]
    [InlineData(AudioQuality.Kbps128, "128K")]
    public void BuildArguments_Mp3AllQualities_MatchesExactFlagsAndUnicodePaths(
        AudioQuality audioQuality,
        string expectedQualityArg)
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Música Español_ç_ñ", "Vídeos con espacios");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin_Español_ç");
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp3,
            outDir,
            AudioQuality: audioQuality);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir);

        Assert.Contains("--no-playlist", args);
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
        Assert.Equal(Path.Combine(outDir, "%(title)s.%(ext)s"), args[IndexOf(args, "-o") + 1]);
        Assert.Equal(request.Url, args[^1]);
    }

    [Fact]
    public void BuildArguments_Mp4BestQuality_UsesUnboundedBestWithMp4Preference()
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Descargas_MP4");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin");
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp4,
            outDir,
            VideoQuality: VideoQuality.Best);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir);

        Assert.Contains("--no-playlist", args);
        Assert.Equal("bv*+ba/b", args[IndexOf(args, "-f") + 1]);
        Assert.Equal("res,ext:mp4:m4a", args[IndexOf(args, "-S") + 1]);
        Assert.Equal("mp4", args[IndexOf(args, "--merge-output-format") + 1]);
        Assert.DoesNotContain("-x", args);
        Assert.DoesNotContain("--download-sections", args);
    }

    [Theory]
    [InlineData(VideoQuality.P2160, 2160)]
    [InlineData(VideoQuality.P1440, 1440)]
    [InlineData(VideoQuality.P1080, 1080)]
    [InlineData(VideoQuality.P720, 720)]
    [InlineData(VideoQuality.P480, 480)]
    public void BuildArguments_Mp4CappedQualities_UsesExactHeightLimitAndSort(
        VideoQuality videoQuality,
        int expectedHeight)
    {
        var outDir = Path.Combine(Path.GetTempPath(), "Descargas_MP4_Español");
        var binDir = Path.Combine(Path.GetTempPath(), "Bin_ç");
        var request = new DownloadRequest(
            "https://www.youtube.com/watch?v=jNQXAC9IVRw",
            DownloadFormat.Mp4,
            outDir,
            VideoQuality: videoQuality);

        var args = YtDlpArgumentBuilder.BuildArguments(request, binDir);

        Assert.Equal($"bv*[height<={expectedHeight}]+ba/b[height<={expectedHeight}]/b", args[IndexOf(args, "-f") + 1]);
        Assert.Equal($"res:{expectedHeight},ext:mp4:m4a", args[IndexOf(args, "-S") + 1]);
        Assert.Equal("mp4", args[IndexOf(args, "--merge-output-format") + 1]);
        Assert.Contains("--no-js-runtimes", args);
        Assert.Equal($"deno:{Path.Combine(binDir, "deno.exe")}", args[IndexOf(args, "--js-runtimes") + 1]);
    }

    [Theory]
    [InlineData(80, 165, "*01:20-02:45", "01-20_02-45")]
    [InlineData(75, null, "*01:15-inf", "01-15_fin")]
    [InlineData(null, 45, "*00:00-00:45", "00-00_00-45")]
    public void BuildArguments_WithClipRangesAndQuality_AddsSectionKeyframesAndValidWindowsSuffix(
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

        Assert.Equal("bv*[height<=1080]+ba/b[height<=1080]/b", args[IndexOf(args, "-f") + 1]);
        Assert.Equal("res:1080,ext:mp4:m4a", args[IndexOf(args, "-S") + 1]);
        Assert.Equal(expectedSection, args[IndexOf(args, "--download-sections") + 1]);
        Assert.Contains("--force-keyframes-at-cuts", args);
        Assert.Equal(
            Path.Combine(outDir, $"%(title)s [{expectedSuffix}].%(ext)s"),
            args[IndexOf(args, "-o") + 1]);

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

        Assert.Equal("320K", args[IndexOf(args, "--audio-quality") + 1]);
        Assert.Equal("*01:02:03-01:05:10", args[IndexOf(args, "--download-sections") + 1]);
        Assert.Contains("--force-keyframes-at-cuts", args);
        Assert.Equal(
            Path.Combine(outDir, "%(title)s [01-02-03_01-05-10].%(ext)s"),
            args[IndexOf(args, "-o") + 1]);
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
