using Microsoft.Extensions.Caching.Memory;

namespace kraftvaerk.umbraco.headless.preview.Backend.Services;

/// <summary>
/// <see cref="IPreviewTokenStore"/> backed by <see cref="IMemoryCache"/>. Tokens live in-process only,
/// so in a load-balanced setup the preview handshake must hit the same instance (sticky sessions).
/// </summary>
public class MemoryCachePreviewTokenStore : IPreviewTokenStore
{
    internal const string HandshakeCacheKeyPrefix = "custom-preview-";
    internal const string PreviewKeysCacheKey = "custom-preview-keys";

    /// <summary>How long the handshake secret in the iframe URL is valid.</summary>
    public static readonly TimeSpan HandshakeLifetime = TimeSpan.FromMinutes(1);

    /// <summary>How long issued preview keys are kept (sliding on every issue/consume).</summary>
    public static readonly TimeSpan PreviewKeyLifetime = TimeSpan.FromHours(1);

    private readonly IMemoryCache _memoryCache;
    private readonly object _previewKeysLock = new();

    public MemoryCachePreviewTokenStore(IMemoryCache memoryCache)
        => _memoryCache = memoryCache;

    public Guid IssueHandshakeSecret(string backofficeUserId)
    {
        var secret = Guid.NewGuid();
        _memoryCache.Set(HandshakeCacheKey(backofficeUserId), secret, HandshakeLifetime);
        return secret;
    }

    public Guid? ExchangeHandshakeSecret(string backofficeUserId, string? secret)
    {
        if (string.IsNullOrEmpty(backofficeUserId)
            || !_memoryCache.TryGetValue(HandshakeCacheKey(backofficeUserId), out Guid expected)
            || !Guid.TryParse(secret, out Guid incoming)
            || incoming != expected)
        {
            return null;
        }

        _memoryCache.Remove(HandshakeCacheKey(backofficeUserId));

        var previewKey = Guid.NewGuid();
        lock (_previewKeysLock)
        {
            HashSet<Guid> keys = _memoryCache.TryGetValue(PreviewKeysCacheKey, out HashSet<Guid>? existing) && existing is not null
                ? existing
                : new HashSet<Guid>();
            keys.Add(previewKey);
            _memoryCache.Set(PreviewKeysCacheKey, keys, PreviewKeyLifetime);
        }

        return previewKey;
    }

    public bool TryConsumePreviewKey(Guid previewKey)
    {
        lock (_previewKeysLock)
        {
            if (!_memoryCache.TryGetValue(PreviewKeysCacheKey, out HashSet<Guid>? keys)
                || keys is null
                || !keys.Remove(previewKey))
            {
                return false;
            }

            _memoryCache.Set(PreviewKeysCacheKey, keys, PreviewKeyLifetime);
            return true;
        }
    }

    private static string HandshakeCacheKey(string backofficeUserId) => HandshakeCacheKeyPrefix + backofficeUserId;
}
