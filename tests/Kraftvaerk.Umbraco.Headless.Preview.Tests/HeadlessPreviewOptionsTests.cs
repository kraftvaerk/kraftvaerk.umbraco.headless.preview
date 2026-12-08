using kraftvaerk.umbraco.headless.preview.Backend.Configuration;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class HeadlessPreviewOptionsTests
{
    [Theory]
    [InlineData("http://localhost:3317/preview")]
    [InlineData("https://www.example.com/preview?mode=draft")]
    public void Absolute_http_urls_are_valid(string url)
        => Assert.Null(new HeadlessPreviewOptions { Url = url }.Validate());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_url_is_reported(string? url)
        => Assert.Contains("No preview URL configured", new HeadlessPreviewOptions { Url = url }.Validate());

    [Theory]
    [InlineData("/preview")]
    [InlineData("localhost:3000/preview")]
    [InlineData("ftp://example.com/preview")]
    [InlineData("javascript:alert(1)")]
    public void Relative_or_non_http_urls_are_rejected(string url)
        => Assert.Contains("absolute http(s) URL", new HeadlessPreviewOptions { Url = url }.Validate());
}
