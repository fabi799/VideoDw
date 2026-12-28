using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class TimeRangeParserTests
{
    [Fact]
    public void TryParse_MmSsBothBounds_FormatsSectionAndSuffix()
    {
        var ok = TimeRangeParser.TryParse("01:20", "02:45", out var range, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(range);
        Assert.Equal("*01:20-02:45", range.ToYtDlpSection());
        Assert.Equal("01-20_02-45", range.ToFilenameSuffix());
        Assert.Equal("01:20 – 02:45", range.ToDisplayString());
    }

    [Fact]
    public void TryParse_HhMmSsBothBounds_FormatsSectionAndSuffix()
    {
        var ok = TimeRangeParser.TryParse("01:02:03", "01:05:10", out var range, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(range);
        Assert.Equal("*01:02:03-01:05:10", range.ToYtDlpSection());
        Assert.Equal("01-02-03_01-05-10", range.ToFilenameSuffix());
    }

    [Fact]
    public void TryParse_StartOnly_UsesInfEndAndFinSuffix()
    {
        var ok = TimeRangeParser.TryParse("01:20", "", out var range, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(range);
        Assert.Equal("*01:20-inf", range.ToYtDlpSection());
        Assert.Equal("01-20_fin", range.ToFilenameSuffix());
        Assert.Equal("01:20 – Fin", range.ToDisplayString());
    }

    [Fact]
    public void TryParse_EndOnly_UsesZeroStart()
    {
        var ok = TimeRangeParser.TryParse("   ", "00:45", out var range, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(range);
        Assert.Equal("*00:00-00:45", range.ToYtDlpSection());
        Assert.Equal("00-00_00-45", range.ToFilenameSuffix());
        Assert.Equal("Inicio – 00:45", range.ToDisplayString());
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("02:00", "02:00")]
    [InlineData("03:10", "01:00")]
    [InlineData("", "00:00")]
    [InlineData("12:99", "15:00")]
    [InlineData("abc", "01:00")]
    [InlineData("01:02:03:04", "02:00:00")]
    [InlineData("-00:10", "00:30")]
    public void TryParse_InvalidRanges_ReturnsFalseWithError(string start, string end)
    {
        var ok = TimeRangeParser.TryParse(start, end, out var range, out var error);

        Assert.False(ok);
        Assert.Null(range);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("01", "02", "03", "01", "05", "10", "*01:02:03-01:05:10", "01-02-03_01-05-10")]
    [InlineData("", "01", "20", "", "02", "45", "*01:20-02:45", "01-20_02-45")]
    [InlineData("", "00", "13", "", "", "", "*00:13-inf", "00-13_fin")]
    [InlineData("", "", "", "", "00", "45", "*00:00-00:45", "00-00_00-45")]
    public void TryParseParts_ValidInputs_FormatsSectionAndSuffix(
        string sh, string sm, string ss,
        string eh, string em, string es,
        string expectedSection,
        string expectedSuffix)
    {
        var ok = TimeRangeParser.TryParseParts(sh, sm, ss, eh, em, es, out var range, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(range);
        Assert.Equal(expectedSection, range.ToYtDlpSection());
        Assert.Equal(expectedSuffix, range.ToFilenameSuffix());
    }

    [Theory]
    [InlineData("", "", "", "", "", "")]
    [InlineData("", "60", "00", "", "02", "00")]
    [InlineData("", "01", "75", "", "02", "00")]
    [InlineData("ab", "00", "00", "", "02", "00")]
    [InlineData("", "02", "00", "", "02", "00")]
    [InlineData("", "03", "00", "", "01", "00")]
    [InlineData("", "", "", "00", "00", "00")]
    public void TryParseParts_InvalidInputs_ReturnsFalseWithError(
        string sh, string sm, string ss,
        string eh, string em, string es)
    {
        var ok = TimeRangeParser.TryParseParts(sh, sm, ss, eh, em, es, out var range, out var error);

        Assert.False(ok);
        Assert.Null(range);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
