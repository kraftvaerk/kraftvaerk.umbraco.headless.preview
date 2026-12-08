using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Internal;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class MemoryCachePreviewTokenStoreTests
{
    private readonly TestClock _clock = new();
    private readonly MemoryCachePreviewTokenStore _store;

    public MemoryCachePreviewTokenStoreTests()
    {
#pragma warning disable CS0618 // ISystemClock is the only way to drive MemoryCache expiry deterministically
        var cache = new MemoryCache(new MemoryCacheOptions { Clock = _clock });
#pragma warning restore CS0618
        _store = new MemoryCachePreviewTokenStore(cache);
    }

    [Fact]
    public void Handshake_secret_can_be_exchanged_once_for_a_preview_key()
    {
        Guid secret = _store.IssueHandshakeSecret("-1");

        Guid? previewKey = _store.ExchangeHandshakeSecret("-1", secret.ToString());

        Assert.NotNull(previewKey);
        Assert.NotEqual(secret, previewKey);
        Assert.Null(_store.ExchangeHandshakeSecret("-1", secret.ToString()));
    }

    [Fact]
    public void Secret_is_bound_to_the_user_it_was_issued_for()
    {
        Guid secret = _store.IssueHandshakeSecret("-1");

        Assert.Null(_store.ExchangeHandshakeSecret("42", secret.ToString()));
        Assert.Null(_store.ExchangeHandshakeSecret(string.Empty, secret.ToString()));
        Assert.NotNull(_store.ExchangeHandshakeSecret("-1", secret.ToString()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Wrong_secret_is_rejected_without_burning_the_real_one(string? wrongSecret)
    {
        Guid secret = _store.IssueHandshakeSecret("-1");

        Assert.Null(_store.ExchangeHandshakeSecret("-1", wrongSecret));
        Assert.NotNull(_store.ExchangeHandshakeSecret("-1", secret.ToString()));
    }

    [Fact]
    public void Issuing_a_new_secret_invalidates_the_previous_one()
    {
        Guid first = _store.IssueHandshakeSecret("-1");
        Guid second = _store.IssueHandshakeSecret("-1");

        Assert.Null(_store.ExchangeHandshakeSecret("-1", first.ToString()));
        Assert.NotNull(_store.ExchangeHandshakeSecret("-1", second.ToString()));
    }

    [Fact]
    public void Handshake_secret_expires_after_one_minute()
    {
        Guid secret = _store.IssueHandshakeSecret("-1");

        _clock.Advance(MemoryCachePreviewTokenStore.HandshakeLifetime + TimeSpan.FromSeconds(1));

        Assert.Null(_store.ExchangeHandshakeSecret("-1", secret.ToString()));
    }

    [Fact]
    public void Preview_key_is_valid_once()
    {
        Guid previewKey = Exchange("-1");

        Assert.True(_store.TryConsumePreviewKey(previewKey));
        Assert.False(_store.TryConsumePreviewKey(previewKey));
    }

    [Fact]
    public void Unknown_preview_key_is_rejected()
    {
        Exchange("-1");

        Assert.False(_store.TryConsumePreviewKey(Guid.NewGuid()));
        Assert.False(_store.TryConsumePreviewKey(Guid.Empty));
    }

    [Fact]
    public void Preview_keys_of_different_users_are_independent()
    {
        Guid a = Exchange("1");
        Guid b = Exchange("2");

        Assert.True(_store.TryConsumePreviewKey(b));
        Assert.True(_store.TryConsumePreviewKey(a));
    }

    [Fact]
    public void Preview_keys_expire_after_the_lifetime()
    {
        Guid previewKey = Exchange("-1");

        _clock.Advance(MemoryCachePreviewTokenStore.PreviewKeyLifetime + TimeSpan.FromSeconds(1));

        Assert.False(_store.TryConsumePreviewKey(previewKey));
    }

    [Fact]
    public async Task Concurrent_exchanges_do_not_lose_preview_keys()
    {
        const int users = 200;
        Guid[] keys = await Task.WhenAll(Enumerable.Range(0, users).Select(i => Task.Run(() => Exchange(i.ToString()))));

        Assert.Equal(users, keys.Distinct().Count());
        Assert.All(keys, key => Assert.True(_store.TryConsumePreviewKey(key)));
    }

    private Guid Exchange(string userId)
    {
        Guid secret = _store.IssueHandshakeSecret(userId);
        return _store.ExchangeHandshakeSecret(userId, secret.ToString()) ?? throw new InvalidOperationException("exchange failed");
    }

#pragma warning disable CS0618
    private sealed class TestClock : ISystemClock
#pragma warning restore CS0618
    {
        public DateTimeOffset UtcNow { get; private set; } = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan by) => UtcNow += by;
    }
}
