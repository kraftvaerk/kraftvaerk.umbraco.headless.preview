using kraftvaerk.umbraco.headless.preview.Backend.Controllers;
using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class CustomPreviewApiControllerTests
{
    private readonly MemoryCachePreviewTokenStore _tokenStore = new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void Valid_handshake_returns_a_usable_preview_key()
    {
        Guid secret = _tokenStore.IssueHandshakeSecret("-1");

        IActionResult result = new CustomPreviewApiController(_tokenStore).Check(secret.ToString(), "-1");

        Guid previewKey = Assert.IsType<Guid>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.True(_tokenStore.TryConsumePreviewKey(previewKey));
    }

    [Theory]
    [InlineData("wrong", "-1")]
    [InlineData(null, "-1")]
    [InlineData("SECRET", "2")]
    [InlineData("SECRET", null)]
    public void Invalid_handshake_is_unauthorized(string? key, string? id)
    {
        Guid secret = _tokenStore.IssueHandshakeSecret("-1");

        IActionResult result = new CustomPreviewApiController(_tokenStore).Check(key == "SECRET" ? secret.ToString() : key, id);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void Handshake_cannot_be_replayed()
    {
        Guid secret = _tokenStore.IssueHandshakeSecret("-1");
        var controller = new CustomPreviewApiController(_tokenStore);

        Assert.IsType<OkObjectResult>(controller.Check(secret.ToString(), "-1"));
        Assert.IsType<UnauthorizedResult>(controller.Check(secret.ToString(), "-1"));
    }
}
