using VideoDw.Core.Services;
using Xunit;

namespace VideoDw.Tests;

public sealed class UrlParserTests
{
    [Fact]
    public void ParseUrls_CleansQuotesSpacesEmptyLinesAndDuplicates()
    {
        var raw = """

            "https://www.youtube.com/watch?v=abc123"
            
              'https://youtu.be/xyz789'  
            https://www.youtube.com/watch?v=ABC123
            ""https://www.youtube.com/watch?v=def456""
               
            """;

        var result = UrlParser.ParseUrls(raw);

        Assert.Equal(3, result.Count);
        Assert.Equal("https://www.youtube.com/watch?v=abc123", result[0]);
        Assert.Equal("https://youtu.be/xyz789", result[1]);
        Assert.Equal("https://www.youtube.com/watch?v=def456", result[2]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n  \t  ")]
    public void ParseUrls_ReturnsEmptyForBlankInput(string? raw)
    {
        Assert.Empty(UrlParser.ParseUrls(raw));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=jNQXAC9IVRw", true)]
    [InlineData("http://youtu.be/jNQXAC9IVRw", true)]
    [InlineData("ftp://example.com/video.mp4", false)]
    [InlineData("not a url", false)]
    [InlineData("", false)]
    public void IsValidHttpUrl_ValidatesSchemeAndHost(string url, bool expected)
    {
        Assert.Equal(expected, UrlParser.IsValidHttpUrl(url));
    }
}
