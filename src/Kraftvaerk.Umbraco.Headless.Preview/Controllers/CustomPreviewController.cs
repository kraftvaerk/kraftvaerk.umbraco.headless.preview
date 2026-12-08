using kraftvaerk.umbraco.headless.preview.Backend.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Umbraco.Cms.Core;

namespace kraftvaerk.umbraco.headless.preview.Backend.Controllers;

[Route("umbraco/preview")]
public class CustomPreviewController : Controller
{
    private readonly string _previewPath;
    private readonly IMemoryCache _memoryCache;

    public CustomPreviewController(
        IConfiguration configuration,
        IMemoryCache memoryCache)
    {
        _previewPath = configuration.GetValue<string>("HeadlessPreview:Url") ?? string.Empty;
        _memoryCache = memoryCache;
    }

    [HttpGet]
    public IActionResult Index([FromQuery] string? id, [FromQuery] string? culture = null, [FromQuery] string? path = null)
    {

        // Explicitly authenticate the Umbraco Backoffice scheme on this *front-end* request
        var authResult = HttpContext
            .AuthenticateAsync(Constants.Security.BackOfficeAuthenticationType)
            .GetAwaiter()
            .GetResult();

        var isBackofficeAuthed = authResult.Succeeded &&
                                 authResult.Principal?.Identity?.IsAuthenticated == true;

        if (!(isBackofficeAuthed))
        {
            return new ContentResult
            {
                Content = PackageConstants.PreviewConstants.UnauthorizedHtml,
                ContentType = "text/html; charset=utf-8",
                StatusCode = 401
            };
        }

        // Build a short-lived handshake key (per user if we have one)
        var backofficeUserId =
            authResult.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? "preview";

        var key = $"custom-preview-{backofficeUserId}";
        var secret = Guid.NewGuid();
        _memoryCache.Set(key, secret, TimeSpan.FromMinutes(1));

        // Prefer the current published content key (works for both normal + preview)
        Guid.TryParse(id, out Guid contentKey);

        var url = $"{_previewPath}?id={contentKey}&secret={secret}&uid={backofficeUserId}&culture={culture}&rand={Guid.NewGuid()}";
        PreviewModel pm = new PreviewModel() { Url = url };
        var html = PackageConstants.PreviewConstants.PreviewHtml.Replace("{0}", url);

        if (string.IsNullOrEmpty(_previewPath))
        {
            html = "<p>No preview path set</p>";
        }

        //output as html here
        return new ContentResult
        {
            Content = html,
            ContentType = "text/html; charset=utf-8",
            StatusCode = 200
        };
    }
}
