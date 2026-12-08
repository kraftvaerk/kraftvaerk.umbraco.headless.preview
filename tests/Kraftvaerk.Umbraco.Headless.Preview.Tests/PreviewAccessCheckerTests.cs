using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NSubstitute;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class PreviewAccessCheckerTests
{
    private DefaultHttpContext _httpContext = new();
    private readonly IPublicAccessService _publicAccessService = Substitute.For<IPublicAccessService>();
    private readonly IPublicAccessChecker _publicAccessChecker = Substitute.For<IPublicAccessChecker>();
    private readonly MemoryCachePreviewTokenStore _tokenStore = new(new MemoryCache(new MemoryCacheOptions()));
    private readonly PreviewAccessChecker _sut;
    private readonly IPublishedContent _content = Substitute.For<IPublishedContent>();

    public PreviewAccessCheckerTests()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(_ => _httpContext);
        _content.Path.Returns("-1,1060");
        _content.Id.Returns(1060);

        _sut = new PreviewAccessChecker(
            accessor,
            _publicAccessService,
            _publicAccessChecker,
            Options.Create(new DeliveryApiSettings()),
            _tokenStore);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("True")]
    public async Task Valid_preview_key_grants_access_even_to_protected_content(string previewHeader)
    {
        ProtectContent();
        SetHeaders(previewHeader, IssuePreviewKey().ToString());

        PublicAccessStatus status = await _sut.MemberHasAccessToAsync(_content);

        Assert.Equal(PublicAccessStatus.AccessAccepted, status);
        _publicAccessService.DidNotReceiveWithAnyArgs().GetEntryForContent(Arg.Any<string>());
    }

    [Fact]
    public async Task Unknown_preview_key_is_denied()
    {
        IssuePreviewKey();
        SetHeaders("true", Guid.NewGuid().ToString());

        Assert.Equal(PublicAccessStatus.AccessDenied, await _sut.MemberHasAccessToAsync(_content));
    }

    [Fact]
    public async Task Preview_key_cannot_be_replayed_in_another_request()
    {
        var previewKey = IssuePreviewKey().ToString();
        SetHeaders("true", previewKey);
        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(_content));

        NewRequest();
        SetHeaders("true", previewKey);
        Assert.Equal(PublicAccessStatus.AccessDenied, await _sut.MemberHasAccessToAsync(_content));
    }

    [Fact]
    public async Task Preview_key_covers_every_item_checked_within_the_same_request()
    {
        // Umbraco 17.5.3+/18.0.2+ re-check member access for each expanded picker item.
        var picked = Substitute.For<IPublishedContent>();
        picked.Path.Returns("-1,1070");
        SetHeaders("true", IssuePreviewKey().ToString());

        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(_content));
        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(picked));
        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(_content));
    }

    [Fact]
    public async Task A_validated_key_does_not_cover_a_different_key_in_the_same_request()
    {
        SetHeaders("true", IssuePreviewKey().ToString());
        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(_content));

        SetHeaders("true", Guid.NewGuid().ToString());
        Assert.Equal(PublicAccessStatus.AccessDenied, await _sut.MemberHasAccessToAsync(_content));
    }

    [Fact]
    public async Task Preview_key_is_ignored_without_the_preview_header()
    {
        Guid previewKey = IssuePreviewKey();
        SetHeaders(preview: null, previewKey.ToString());

        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(_content));
        _publicAccessService.Received(1).GetEntryForContent("-1,1060");
        Assert.True(_tokenStore.TryConsumePreviewKey(previewKey)); // not consumed
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public async Task Preview_request_without_a_usable_key_falls_back_to_public_access_rules(string? previewKey)
    {
        SetHeaders("true", previewKey);

        Assert.Equal(PublicAccessStatus.AccessAccepted, await _sut.MemberHasAccessToAsync(_content));
        _publicAccessService.Received(1).GetEntryForContent("-1,1060");
    }

    [Fact]
    public async Task Protected_content_without_member_authorization_is_not_logged_in()
    {
        ProtectContent();

        Assert.Equal(PublicAccessStatus.NotLoggedIn, await _sut.MemberHasAccessToAsync(_content));
    }

    [Fact]
    public async Task Member_access_is_anonymous_when_member_authorization_is_disabled()
    {
        var access = await _sut.MemberAccessAsync();

        Assert.Null(access.MemberKey);
        Assert.Null(access.MemberRoles);
    }

    private Guid IssuePreviewKey()
    {
        Guid secret = _tokenStore.IssueHandshakeSecret("-1");
        return _tokenStore.ExchangeHandshakeSecret("-1", secret.ToString())!.Value;
    }

    private void NewRequest() => _httpContext = new DefaultHttpContext();

    private void SetHeaders(string? preview, string? previewKey)
    {
        if (preview is not null)
        {
            _httpContext.Request.Headers[PreviewAccessChecker.PreviewHeaderName] = preview;
        }

        if (previewKey is not null)
        {
            _httpContext.Request.Headers[PreviewAccessChecker.PreviewKeyHeaderName] = previewKey;
        }
    }

    private void ProtectContent()
        => _publicAccessService.GetEntryForContent("-1,1060")
            .Returns(new PublicAccessEntry(Guid.NewGuid(), 1060, 1061, 1062, Array.Empty<PublicAccessRule>()));
}
