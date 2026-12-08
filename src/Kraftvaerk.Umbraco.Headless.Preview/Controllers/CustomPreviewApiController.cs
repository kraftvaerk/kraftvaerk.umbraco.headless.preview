using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace kraftvaerk.umbraco.headless.preview.Backend.Controllers;

/// <summary>
/// Handshake endpoint for the frontend: exchanges the short-lived secret from the iframe URL
/// for a preview key that is sent as <c>X-UMB-PREVIEW</c> to the Delivery API.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class CustomPreviewApiController : Controller
{
    private readonly IPreviewTokenStore _tokenStore;

    public CustomPreviewApiController(IPreviewTokenStore tokenStore)
        => _tokenStore = tokenStore;

    /// <summary>
    /// <c>GET /api/custompreviewapi/check?key={secret}&amp;id={uid}</c>.
    /// Returns <c>200</c> with the preview key (a JSON string) or <c>401</c>.
    /// </summary>
    [HttpGet("check")]
    public IActionResult Check(string? key, string? id)
    {
        Guid? previewKey = _tokenStore.ExchangeHandshakeSecret(id ?? string.Empty, key);
        return previewKey is null ? Unauthorized() : Ok(previewKey.Value);
    }
}
