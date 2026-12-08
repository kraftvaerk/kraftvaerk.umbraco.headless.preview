using System.Net;
using System.Security.Claims;
using kraftvaerk.umbraco.headless.preview.Backend.Configuration;
using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;

namespace kraftvaerk.umbraco.headless.preview.Backend.Controllers;

/// <summary>
/// Replaces Umbraco's built-in preview page with an iframe that loads the configured headless frontend.
/// </summary>
[Route("umbraco/preview")]
public class CustomPreviewController : Controller
{
    private readonly IOptionsMonitor<HeadlessPreviewOptions> _options;
    private readonly IPreviewTokenStore _tokenStore;

    public CustomPreviewController(
        IOptionsMonitor<HeadlessPreviewOptions> options,
        IPreviewTokenStore tokenStore)
    {
        _options = options;
        _tokenStore = tokenStore;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] string? id, [FromQuery] string? culture = null, [FromQuery] string? path = null)
    {
        // Explicitly authenticate the Umbraco backoffice scheme on this *front-end* request.
        AuthenticateResult authResult = await HttpContext.AuthenticateAsync(Constants.Security.BackOfficeAuthenticationType);

        if (!authResult.Succeeded || authResult.Principal?.Identity?.IsAuthenticated != true)
        {
            return Html(PackageConstants.PreviewConstants.UnauthorizedHtml, StatusCodes.Status401Unauthorized);
        }

        HeadlessPreviewOptions options = _options.CurrentValue;
        var configurationError = options.Validate();
        if (configurationError is not null)
        {
            return Html($"<p>{WebUtility.HtmlEncode(configurationError)}</p>", StatusCodes.Status200OK);
        }

        // The short-lived handshake secret is bound to the backoffice user.
        var backofficeUserId = authResult.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "preview";
        Guid secret = _tokenStore.IssueHandshakeSecret(backofficeUserId);

        Guid.TryParse(id, out Guid contentKey);

        var url = PreviewUrlBuilder.Build(options.Url!, contentKey, secret, backofficeUserId, culture, Guid.NewGuid());
        var html = PackageConstants.PreviewConstants.PreviewHtml.Replace("{0}", WebUtility.HtmlEncode(url));

        return Html(html, StatusCodes.Status200OK);
    }

    private static ContentResult Html(string content, int statusCode) => new()
    {
        Content = content,
        ContentType = "text/html; charset=utf-8",
        StatusCode = statusCode,
    };
}
