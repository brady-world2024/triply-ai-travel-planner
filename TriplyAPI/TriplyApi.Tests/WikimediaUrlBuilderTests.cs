using TriplyApi.Services.PoiImages;

namespace TriplyApi.Tests;

public sealed class WikimediaUrlBuilderTests
{
    [Fact]
    public void BuildFromFileName_BuildsExpectedUrls()
    {
        var sut = new WikimediaUrlBuilder();

        var result = sut.BuildFromFileName("My Photo.jpg");

        Assert.Equal("wikimedia", result.Source);
        Assert.Equal(
            "https://commons.wikimedia.org/wiki/Special:FilePath/My%20Photo.jpg?width=1200",
            result.Url
        );
        Assert.Equal(
            "https://commons.wikimedia.org/wiki/File:My%20Photo.jpg",
            result.PageUrl
        );
        Assert.Contains("Wikimedia Commons", result.AttributionText);
    }
}
