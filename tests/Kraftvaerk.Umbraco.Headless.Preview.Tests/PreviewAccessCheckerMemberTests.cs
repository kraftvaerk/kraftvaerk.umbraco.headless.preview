using System.Security.Claims;
using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using OpenIddict.Validation.AspNetCore;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

/// <summary>
/// The non-preview path must behave exactly like Umbraco's own RequestMemberAccessService when
/// member authorization is enabled. These tests also exercise every Umbraco API the checker binds to,
/// which is what catches binary breaks between Umbraco 17 and 18 (see PublishedContentCompat).
/// </summary>
public class PreviewAccessCheckerMemberTests
{
    private static readonly Guid MemberKey = Guid.Parse("5d0b8a3e-7f6c-4e1a-9b2d-3c4e5f6a7b8c");

    private readonly IPublicAccessService _publicAccessService = Substitute.For<IPublicAccessService>();
    private readonly IPublicAccessChecker _publicAccessChecker = Substitute.For<IPublicAccessChecker>();
    private readonly IAuthenticationService _authentication = Substitute.For<IAuthenticationService>();
    private readonly IPublishedContent _content = Substitute.For<IPublishedContent>();
    private readonly PreviewAccessChecker _sut;

    public PreviewAccessCheckerMemberTests()
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(_authentication).BuildServiceProvider(),
        };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        _content.Path.Returns("-1,1060");
        _content.Id.Returns(1060);
        _publicAccessService.GetEntryForContent("-1,1060")
            .Returns(new PublicAccessEntry(Guid.NewGuid(), 1060, 1061, 1062, Array.Empty<PublicAccessRule>()));

        var settings = new DeliveryApiSettings
        {
            MemberAuthorization = new DeliveryApiSettings.MemberAuthorizationSettings
            {
                AuthorizationCodeFlow = new DeliveryApiSettings.AuthorizationCodeFlowSettings { Enabled = true },
            },
        };

        _sut = new PreviewAccessChecker(
            accessor,
            _publicAccessService,
            _publicAccessChecker,
            Options.Create(settings),
            new MemoryCachePreviewTokenStore(new MemoryCache(new MemoryCacheOptions())));
    }

    [Fact]
    public async Task Protected_content_is_not_logged_in_without_a_member_token()
    {
        _authentication.AuthenticateAsync(Arg.Any<HttpContext>(), OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .Returns(AuthenticateResult.NoResult());

        Assert.Equal(PublicAccessStatus.NotLoggedIn, await _sut.MemberHasAccessToAsync(_content));
    }

    [Theory]
    [InlineData(PublicAccessStatus.AccessAccepted)]
    [InlineData(PublicAccessStatus.AccessDenied)]
    public async Task Protected_content_is_checked_for_the_signed_in_member(PublicAccessStatus expected)
    {
        ClaimsPrincipal member = SignInMember();
        _publicAccessChecker.HasMemberAccessToContentAsync(1060, member).Returns(expected);

        Assert.Equal(expected, await _sut.MemberHasAccessToAsync(_content));
        await _publicAccessChecker.Received(1).HasMemberAccessToContentAsync(1060, member);
    }

    [Fact]
    public async Task Member_access_exposes_member_key_and_roles()
    {
        SignInMember();

        var access = await _sut.MemberAccessAsync();

        Assert.Equal(MemberKey, access.MemberKey);
        Assert.Equal(["editors", "vip"], access.MemberRoles);
    }

    private ClaimsPrincipal SignInMember()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(Constants.OAuthClaims.MemberKey, MemberKey.ToString()),
                new Claim(Constants.OAuthClaims.MemberRoles, "editors,vip"),
            ],
            OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme));

        _authentication.AuthenticateAsync(Arg.Any<HttpContext>(), OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .Returns(AuthenticateResult.Success(new AuthenticationTicket(principal, OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)));
        return principal;
    }
}
