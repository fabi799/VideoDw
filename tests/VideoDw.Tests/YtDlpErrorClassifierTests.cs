using System.ComponentModel;
using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class YtDlpErrorClassifierTests
{
    [Theory]
    [InlineData("[download] Live Stream Title does not pass filter (!is_live), skipping ..", YtDlpErrorCategory.LiveStreamActive)]
    [InlineData("ERROR: [WinError 5] Access is denied: 'yt-dlp.exe'", YtDlpErrorCategory.AccessDeniedOrAntivirus)]
    [InlineData("ERROR: [youtube] abc: Private video. Sign in if you've been granted access to this video", YtDlpErrorCategory.PrivateOrDeleted)]
    [InlineData("ERROR: [youtube] abc: Video unavailable. This video has been removed by the uploader", YtDlpErrorCategory.PrivateOrDeleted)]
    [InlineData("ERROR: [youtube] abc: Sign in to confirm your age. This video may be inappropriate", YtDlpErrorCategory.AgeOrLoginRequired)]
    [InlineData("ERROR: [youtube] abc: Sign in to confirm you're not a bot. Use --cookies-from-browser", YtDlpErrorCategory.AgeOrLoginRequired)]
    [InlineData("ERROR: [youtube] abc: The uploader has not made this video available in your country", YtDlpErrorCategory.GeoBlocked)]
    [InlineData("ERROR: [generic] 'not-a-link' is not a valid URL", YtDlpErrorCategory.InvalidUrl)]
    [InlineData("ERROR: Unsupported URL: https://example.com/nope", YtDlpErrorCategory.InvalidUrl)]
    [InlineData("ERROR: Unable to download webpage: <urlopen error [Errno 11001] getaddrinfo failed>", YtDlpErrorCategory.NetworkError)]
    [InlineData("ERROR: [youtube] abc: Unable to extract uploader id; please report this issue", YtDlpErrorCategory.ExtractorOrFormatError)]
    [InlineData("ERROR: [youtube] abc: Requested format is not available", YtDlpErrorCategory.ExtractorOrFormatError)]
    [InlineData("ERROR: unable to download video data: HTTP Error 403: Forbidden", YtDlpErrorCategory.ExtractorOrFormatError)]
    public void Classify_KnownYtDlpErrors_ReturnsExpectedCategoryAndSpanishGuidance(
        string stderrLine,
        YtDlpErrorCategory expectedCategory)
    {
        var classified = YtDlpErrorClassifier.Classify([stderrLine], exitCode: 1);

        Assert.Equal(expectedCategory, classified.Category);
        Assert.False(string.IsNullOrWhiteSpace(classified.ShortMessage));
        Assert.False(string.IsNullOrWhiteSpace(classified.RecommendedAction));
    }

    [Fact]
    public void Classify_ExtractorError_RecommendsUpdatingYtDlp()
    {
        var classified = YtDlpErrorClassifier.Classify("ERROR: Signature extraction failed", exitCode: 1);

        Assert.Equal(YtDlpErrorCategory.ExtractorOrFormatError, classified.Category);
        Assert.Contains("Actualizar yt-dlp", classified.RecommendedAction, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classify_LiveStreamFilterRejection_ReturnsExactSpanishMessage()
    {
        var classified = YtDlpErrorClassifier.Classify(
            "[download] Evento en directo does not pass filter (!is_live), skipping ..",
            exitCode: 0);

        Assert.Equal(YtDlpErrorCategory.LiveStreamActive, classified.Category);
        Assert.Contains("directo en emisión", classified.ToDisplayMessage(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ClassifyException_UnauthorizedAccessAndWin32_ReturnsAntivirusGuidance()
    {
        var unauth = YtDlpErrorClassifier.ClassifyException(new UnauthorizedAccessException("Access denied"));
        var win32 = YtDlpErrorClassifier.ClassifyException(new Win32Exception(5, "Access is denied"));

        Assert.Equal(YtDlpErrorCategory.AccessDeniedOrAntivirus, unauth.Category);
        Assert.Equal(YtDlpErrorCategory.AccessDeniedOrAntivirus, win32.Category);
        Assert.Contains("antivirus", unauth.ToDisplayMessage(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("antivirus", win32.ToDisplayMessage(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classify_UnknownError_IncludesExitCodeAndLogHint()
    {
        var classified = YtDlpErrorClassifier.Classify("Some unexpected failure", exitCode: 42);

        Assert.Equal(YtDlpErrorCategory.Unknown, classified.Category);
        Assert.Contains("42", classified.ShortMessage);
        Assert.Contains("registro", classified.RecommendedAction, StringComparison.OrdinalIgnoreCase);
    }
}
