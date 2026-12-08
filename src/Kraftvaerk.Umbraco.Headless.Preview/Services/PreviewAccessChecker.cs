using kraftvaerk.umbraco.headless.preview.Backend.Compat;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DeliveryApi;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.DeliveryApi;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace kraftvaerk.umbraco.headless.preview.Backend.Services;

/// <summary>
/// Replacement for Umbraco's Delivery API <c>RequestMemberAccessService</c>. Preview requests
/// (<c>Preview: true</c>) carrying an <c>X-UMB-PREVIEW</c> header are only granted access when the
/// header holds a valid preview key issued by <see cref="IPreviewTokenStore"/>; everything else falls back
/// to Umbraco's default public access (member) rules, which this class mirrors 1:1.
/// </summary>
public class PreviewAccessChecker : IRequestMemberAccessService
{
    public const string PreviewHeaderName = "Preview";
    public const string PreviewKeyHeaderName = "X-UMB-PREVIEW";

    private static readonly object ValidatedPreviewKeyItem = new();

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IPublicAccessService _publicAccessService;
    private readonly IPublicAccessChecker _publicAccessChecker;
    private readonly DeliveryApiSettings _deliveryApiSettings;
    private readonly IPreviewTokenStore _tokenStore;

    public PreviewAccessChecker(
        IHttpContextAccessor httpContextAccessor,
        IPublicAccessService publicAccessService,
        IPublicAccessChecker publicAccessChecker,
        IOptions<DeliveryApiSettings> deliveryApiSettings,
        IPreviewTokenStore tokenStore)
    {
        _httpContextAccessor = httpContextAccessor;
        _publicAccessService = publicAccessService;
        _publicAccessChecker = publicAccessChecker;
        _tokenStore = tokenStore;
        _deliveryApiSettings = deliveryApiSettings.Value;
    }

    public async Task<PublicAccessStatus> MemberHasAccessToAsync(IPublishedContent content)
    {
        HttpContext? httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is not null
            && string.Equals(httpContext.Request.Headers[PreviewHeaderName], "true", StringComparison.OrdinalIgnoreCase))
        {
            string? previewKey = httpContext.Request.Headers[PreviewKeyHeaderName];
            if (!string.IsNullOrEmpty(previewKey) && Guid.TryParse(previewKey, out Guid previewGuid))
            {
                return HasValidPreviewKey(httpContext, previewGuid)
                    ? PublicAccessStatus.AccessAccepted
                    : PublicAccessStatus.AccessDenied;
            }
        }

        // Default Umbraco behaviour (copied from Umbraco.Cms.Api.Delivery.Services.RequestMemberAccessService).
        PublicAccessEntry? publicAccessEntry = _publicAccessService.GetEntryForContent(content.Path);
        if (publicAccessEntry is null)
        {
            return PublicAccessStatus.AccessAccepted;
        }

        ClaimsPrincipal? requestPrincipal = await GetRequestPrincipal();
        if (requestPrincipal is null)
        {
            return PublicAccessStatus.NotLoggedIn;
        }

        return await _publicAccessChecker.HasMemberAccessToContentAsync(PublishedContentCompat.GetId(content), requestPrincipal);
    }

    public async Task<ProtectedAccess> MemberAccessAsync()
    {
        ClaimsPrincipal? requestPrincipal = await GetRequestPrincipal();
        return new ProtectedAccess(MemberKey(requestPrincipal), MemberRoles(requestPrincipal));
    }

    /// <summary>
    /// A preview key is consumed once per HTTP request. Umbraco (17.5.3+, 18.0.2+) checks member access
    /// again for every item it expands (content pickers etc.), so the key stays valid for the rest of the
    /// request that consumed it.
    /// </summary>
    private bool HasValidPreviewKey(HttpContext httpContext, Guid previewKey)
    {
        if (httpContext.Items.TryGetValue(ValidatedPreviewKeyItem, out var validated) && validated is Guid key && key == previewKey)
        {
            return true;
        }

        if (!_tokenStore.TryConsumePreviewKey(previewKey))
        {
            return false;
        }

        httpContext.Items[ValidatedPreviewKeyItem] = previewKey;
        return true;
    }

    private async Task<ClaimsPrincipal?> GetRequestPrincipal()
    {
        // exit fast if no member authorization is enabled whatsoever
        if (_deliveryApiSettings.MemberAuthorizationIsEnabled() is false)
        {
            return null;
        }

        HttpContext httpContext = _httpContextAccessor.GetRequiredHttpContext();
        AuthenticateResult result = await httpContext.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        return result.Succeeded
            ? result.Principal
            : null;
    }

    private static Guid? MemberKey(ClaimsPrincipal? claimsPrincipal)
        => claimsPrincipal is not null && Guid.TryParse(claimsPrincipal.GetClaim(Constants.OAuthClaims.MemberKey), out Guid memberKey)
            ? memberKey
            : null;

    private static string[]? MemberRoles(ClaimsPrincipal? claimsPrincipal)
        => claimsPrincipal?.GetClaim(Constants.OAuthClaims.MemberRoles)?.Split(Constants.CharArrays.Comma);
}
