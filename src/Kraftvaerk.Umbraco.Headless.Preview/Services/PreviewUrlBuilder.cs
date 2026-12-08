namespace kraftvaerk.umbraco.headless.preview.Backend.Services;

/// <summary>
/// Builds the frontend preview URL that is loaded in the preview iframe.
/// </summary>
public static class PreviewUrlBuilder
{
    /// <summary>
    /// Appends the preview query parameters (<c>id</c>, <c>secret</c>, <c>uid</c>, <c>culture</c>, <c>rand</c>)
    /// to <paramref name="baseUrl"/>. Values are URL-encoded; an existing query string / fragment on the base URL is kept.
    /// </summary>
    public static string Build(string baseUrl, Guid contentKey, Guid secret, string backofficeUserId, string? culture, Guid cacheBuster)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);

        var fragment = string.Empty;
        var hashIndex = baseUrl.IndexOf('#');
        if (hashIndex >= 0)
        {
            fragment = baseUrl[hashIndex..];
            baseUrl = baseUrl[..hashIndex];
        }

        var separator = baseUrl.Contains('?')
            ? (baseUrl.EndsWith('?') || baseUrl.EndsWith('&') ? string.Empty : "&")
            : "?";

        return baseUrl + separator
            + "id=" + contentKey
            + "&secret=" + secret
            + "&uid=" + Uri.EscapeDataString(backofficeUserId)
            + "&culture=" + Uri.EscapeDataString(culture ?? string.Empty)
            + "&rand=" + cacheBuster
            + fragment;
    }
}
