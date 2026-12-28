using VideoDw.Core.Models;
using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class YtDlpProgressParserTests
{
    [Fact]
    public void ParseLine_StructuredProgressTemplate_ExtractsPercentSpeedEta()
    {
        var update = YtDlpProgressParser.ParseLine("VIDEODW_PROG| 45.2%| 3.45MiB/s|00:12");

        Assert.Equal(45.2, update.Percentage);
        Assert.Equal("3.45MiB/s", update.Speed);
        Assert.Equal("00:12", update.Eta);
        Assert.Equal(DownloadStatus.Downloading, update.StatusHint);
    }

    [Fact]
    public void ParseLine_StandardYtDlpLine_ExtractsPercentSpeedEta()
    {
        var update = YtDlpProgressParser.ParseLine(
            "[download]  67.8% of   24.50MiB at    4.10MiB/s ETA 00:02");

        Assert.Equal(67.8, update.Percentage);
        Assert.Equal("4.10MiB/s", update.Speed);
        Assert.Equal("00:02", update.Eta);
        Assert.Equal(DownloadStatus.Downloading, update.StatusHint);
    }

    [Fact]
    public void ParseLine_UnicodeTitleAndFileMarkers_ArePreserved()
    {
        var titleUpdate = YtDlpProgressParser.ParseLine("VIDEODW_TITLE|Canción de España — Niño & Barça");
        var fileUpdate = YtDlpProgressParser.ParseLine("VIDEODW_FILE|Canción de España [00-02_00-07].mp4");

        Assert.Equal("Canción de España — Niño & Barça", titleUpdate.Title);
        Assert.Equal("Canción de España [00-02_00-07].mp4", fileUpdate.FinalFilePath);
    }

    [Theory]
    [InlineData("[ExtractAudio] Destination: song.mp3")]
    [InlineData("[Merger] Merging formats into \"video.mp4\"")]
    [InlineData("[EmbedThumbnail] ffmpeg: Adding thumbnail to \"song.mp3\"")]
    [InlineData("[Metadata] Adding metadata to \"song.mp3\"")]
    [InlineData("frame=  120 fps= 45 q=28.0 size=     256KiB time=00:00:04.20 bitrate= 499.3kbits/s speed=1.85x")]
    [InlineData("size=     128KiB time=00:00:05.00 bitrate= 209.7kbits/s speed=12.4x")]
    public void ParseLine_PostProcessingAndFfmpegClipLines_ReturnProcessingStatus(string line)
    {
        var update = YtDlpProgressParser.ParseLine(line);
        Assert.Equal(DownloadStatus.Processing, update.StatusHint);
    }
}
