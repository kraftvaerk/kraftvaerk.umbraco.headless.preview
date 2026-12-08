using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using System.Security.Claims;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DeliveryApi;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.DeliveryApi;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace kraftvaerk.umbraco.headless.preview.Backend.Services;

public class PreviewAccessChecker : IRequestMemberAccessService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IPublicAccessService _publicAccessService;
    private readonly IPublicAccessChecker _publicAccessChecker;
    private readonly DeliveryApiSettings _deliveryApiSettings;
    private readonly IMemoryCache _memoryCache;

    public PreviewAccessChecker(
        IHttpContextAccessor httpContextAccessor,
        IPublicAccessService publicAccessService,
        IPublicAccessChecker publicAccessChecker,
        IOptions<DeliveryApiSettings> deliveryApiSettings,
        IMemoryCache memoryCache)
    {
        _httpContextAccessor = httpContextAccessor;
        _publicAccessService = publicAccessService;
        _publicAccessChecker = publicAccessChecker;
        _memoryCache = memoryCache;
        _deliveryApiSettings = deliveryApiSettings.Value;
    }
    public async Task<PublicAccessStatus> MemberHasAccessToAsync(IPublishedContent content)
    {
        _memoryCache.TryGetValue("custom-preview-keys", out List<Guid>? previewKeys);

        var isPreview = _httpContextAccessor.HttpContext != null ?
            _httpContextAccessor.HttpContext.Request.Headers["Preview"] == "true" : false;

        if (isPreview && _httpContextAccessor.HttpContext != null)
        {
            var previewKey = _httpContextAccessor.HttpContext.Request.Headers["X-UMB-PREVIEW"];
            if (!string.IsNullOrEmpty(previewKey) && Guid.TryParse(previewKey, out Guid previewGuid))
            {
                if (previewKeys is null || !previewKeys.Contains(previewGuid))
                {
                    return PublicAccessStatus.AccessDenied;
                }
                else
                {
                    previewKeys?.Remove(previewGuid);
                    _memoryCache.Set("custom-preview-keys", previewKeys, TimeSpan.FromHours(1));
                    return PublicAccessStatus.AccessAccepted;
                }
            }
        }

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



        return await _publicAccessChecker.HasMemberAccessToContentAsync(content.Id, requestPrincipal);
    }

    public async Task<ProtectedAccess> MemberAccessAsync()
    {
        ClaimsPrincipal? requestPrincipal = await GetRequestPrincipal();
        return new ProtectedAccess(MemberKey(requestPrincipal), MemberRoles(requestPrincipal));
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
