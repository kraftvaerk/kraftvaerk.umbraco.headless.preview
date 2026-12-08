using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using kraftvaerk.umbraco.headless.preview.Backend.Configuration;
using kraftvaerk.umbraco.headless.preview.Backend.Controllers;
using kraftvaerk.umbraco.headless.preview.Backend.PackageConstants;
using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Umbraco.Cms.Core;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class CustomPreviewControllerTests
{
    private const string ContentKey = "3c9e8f20-6a1b-4d2c-8e3f-5a6b7c8d9e01";

    private readonly IAuthenticationService _authentication = Substitute.For<IAuthenticationService>();
    private readonly MemoryCachePreviewTokenStore _tokenStore = new(new MemoryCache(new MemoryCacheOptions()));
    private readonly HeadlessPreviewOptions _options = new() { Url = "http://localhost:3317/preview" };

    [Fact]
    public async Task Anonymous_request_gets_the_login_prompt()
    {
        _authentication.AuthenticateAsync(Arg.Any<HttpContext>(), Constants.Security.BackOfficeAuthenticationType)
            .Returns(AuthenticateResult.NoResult());

        ContentResult result = await Invoke(ContentKey);

        Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
        Assert.Equal(PreviewConstants.UnauthorizedHtml, result.Content);
    }

    [Fact]
    public async Task Backoffice_user_gets_an_iframe_pointing_at_the_frontend()
    {
        SignIn("-1");

        ContentResult result = await Invoke(ContentKey, "en-US");

        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Equal("text/html; charset=utf-8", result.ContentType);

        Uri iframe = IframeSrc(result);
        Assert.Equal("http://localhost:3317/preview", iframe.GetLeftPart(UriPartial.Path));

        var query = QueryHelpers.ParseQuery(iframe.Query);
        Assert.Equal(ContentKey, query["id"].ToString());
        Assert.Equal("-1", query["uid"].ToString());
        Assert.Equal("en-US", query["culture"].ToString());
        Assert.True(Guid.TryParse(query["rand"], out _));

        // The secret in the iframe URL is the one the frontend can exchange for a preview key.
        Assert.NotNull(_tokenStore.ExchangeHandshakeSecret("-1", query["secret"]));
    }

    [Fact]
    public async Task Each_preview_gets_a_fresh_secret_and_cache_buster()
    {
        SignIn("-1");

        var first = QueryHelpers.ParseQuery(IframeSrc(await Invoke(ContentKey)).Query);
        var second = QueryHelpers.ParseQuery(IframeSrc(await Invoke(ContentKey)).Query);

        Assert.NotEqual(first["secret"], second["secret"]);
        Assert.NotEqual(first["rand"], second["rand"]);
        Assert.Null(_tokenStore.ExchangeHandshakeSecret("-1", first["secret"]));
        Assert.NotNull(_tokenStore.ExchangeHandshakeSecret("-1", second["secret"]));
    }

    [Fact]
    public async Task Culture_is_not_reflected_unencoded_into_the_page()
    {
        SignIn("-1");
        const string payload = "\"><script>alert(1)</script>";

        ContentResult result = await Invoke(ContentKey, payload);

        Assert.DoesNotContain("<script>alert", result.Content);
        Assert.Equal(payload, QueryHelpers.ParseQuery(IframeSrc(result).Query)["culture"].ToString());
    }

    [Fact]
    public async Task Invalid_content_id_falls_back_to_an_empty_key()
    {
        SignIn("-1");

        ContentResult result = await Invoke("1060");

        Assert.Equal(Guid.Empty.ToString(), QueryHelpers.ParseQuery(IframeSrc(result).Query)["id"].ToString());
    }

    [Fact]
    public async Task User_without_a_name_identifier_uses_the_shared_preview_bucket()
    {
        SignIn(userId: null);

        ContentResult result = await Invoke(ContentKey);

        Assert.Equal("preview", QueryHelpers.ParseQuery(IframeSrc(result).Query)["uid"].ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/relative")]
    public async Task Missing_or_invalid_configuration_is_explained_instead_of_rendering_a_broken_iframe(string? url)
    {
        SignIn("-1");
        _options.Url = url;

        ContentResult result = await Invoke(ContentKey);

        Assert.DoesNotContain("<iframe", result.Content);
        Assert.Contains("HeadlessPreview:Url", result.Content);
    }

    private async Task<ContentResult> Invoke(string? id, string? culture = null)
    {
        var monitor = Substitute.For<IOptionsMonitor<HeadlessPreviewOptions>>();
        monitor.CurrentValue.Returns(_options);

        var controller = new CustomPreviewController(monitor, _tokenStore)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = new ServiceCollection().AddSingleton(_authentication).BuildServiceProvider(),
                },
            },
        };

        return Assert.IsType<ContentResult>(await controller.Index(id, culture));
    }

    private void SignIn(string? userId)
    {
        var claims = userId is null ? Array.Empty<Claim>() : [new Claim(ClaimTypes.NameIdentifier, userId)];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Constants.Security.BackOfficeAuthenticationType));
        _authentication.AuthenticateAsync(Arg.Any<HttpContext>(), Constants.Security.BackOfficeAuthenticationType)
            .Returns(AuthenticateResult.Success(new AuthenticationTicket(principal, Constants.Security.BackOfficeAuthenticationType)));
    }

    private static Uri IframeSrc(ContentResult result)
    {
        Match match = Regex.Match(result.Content!, "<iframe id=\"preview-frame\" src=\"([^\"]+)\"");
        Assert.True(match.Success, "iframe not found in preview html");
        return new Uri(WebUtility.HtmlDecode(match.Groups[1].Value));
    }
}
