namespace kraftvaerk.umbraco.headless.preview.Backend.Configuration;

/// <summary>
/// Options bound from the <c>HeadlessPreview</c> section of appsettings.
/// </summary>
public class HeadlessPreviewOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "HeadlessPreview";

    /// <summary>
    /// Absolute http(s) URL of the frontend preview entry point, e.g. <c>https://localhost:3000/preview</c>.
    /// The package appends <c>id</c>, <c>secret</c>, <c>uid</c>, <c>culture</c> and <c>rand</c> query parameters.
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    /// Validates <see cref="Url"/>. Returns <c>null</c> when valid, otherwise a human readable error.
    /// </summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            return $"No preview URL configured. Set '{SectionName}:Url' in appsettings.json.";
        }

        if (!Uri.TryCreate(Url, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return $"The configured preview URL '{SectionName}:Url' must be an absolute http(s) URL.";
        }

        return null;
    }
}
