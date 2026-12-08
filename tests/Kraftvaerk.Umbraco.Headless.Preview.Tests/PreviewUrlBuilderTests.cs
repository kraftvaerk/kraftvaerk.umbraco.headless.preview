using kraftvaerk.umbraco.headless.preview.Backend.Services;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class PreviewUrlBuilderTests
{
    private static readonly Guid ContentKey = Guid.Parse("3c9e8f20-6a1b-4d2c-8e3f-5a6b7c8d9e01");
    private static readonly Guid Secret = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid Rand = Guid.Parse("99999999-8888-7777-6666-555555555555");

    [Fact]
    public void Appends_all_parameters_in_the_documented_order()
    {
        var url = PreviewUrlBuilder.Build("http://localhost:5173/preview", ContentKey, Secret, "-1", "en-US", Rand);

        Assert.Equal(
            "http://localhost:5173/preview?id=3c9e8f20-6a1b-4d2c-8e3f-5a6b7c8d9e01&secret=11111111-2222-3333-4444-555555555555&uid=-1&culture=en-US&rand=99999999-8888-7777-6666-555555555555",
            url);
    }

    [Fact]
    public void Keeps_an_empty_culture_parameter_when_no_culture_is_given()
    {
        var url = PreviewUrlBuilder.Build("https://site/preview", ContentKey, Secret, "1", null, Rand);

        Assert.Contains("&culture=&rand=", url);
    }

    [Theory]
    [InlineData("https://site/preview?mode=draft", "https://site/preview?mode=draft&id=")]
    [InlineData("https://site/preview?", "https://site/preview?id=")]
    [InlineData("https://site/preview?a=1&", "https://site/preview?a=1&id=")]
    public void Joins_onto_an_existing_query_string(string baseUrl, string expectedPrefix)
    {
        var url = PreviewUrlBuilder.Build(baseUrl, ContentKey, Secret, "1", null, Rand);

        Assert.StartsWith(expectedPrefix, url);
        Assert.Single(url.Split('?').Skip(1));
    }

    [Fact]
    public void Keeps_a_fragment_at_the_end()
    {
        var url = PreviewUrlBuilder.Build("https://site/#/preview", ContentKey, Secret, "1", "da", Rand);

        Assert.StartsWith("https://site/?id=", url);
        Assert.EndsWith("#/preview", url);
    }

    [Fact]
    public void Url_encodes_user_controlled_values()
    {
        var url = PreviewUrlBuilder.Build("https://site/preview", ContentKey, Secret, "a b&c", "\"><script>alert(1)</script>", Rand);

        Assert.Contains("&uid=a%20b%26c&", url);
        Assert.DoesNotContain("<script>", url);
        Assert.DoesNotContain("\"", url);

        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(url).Query);
        Assert.Equal("\"><script>alert(1)</script>", query["culture"].ToString());
        Assert.Equal("a b&c", query["uid"].ToString());
    }

    [Fact]
    public void Uses_an_empty_guid_for_unknown_content()
    {
        var url = PreviewUrlBuilder.Build("https://site/preview", Guid.Empty, Secret, "1", null, Rand);

        Assert.Contains("id=00000000-0000-0000-0000-000000000000", url);
    }
}
