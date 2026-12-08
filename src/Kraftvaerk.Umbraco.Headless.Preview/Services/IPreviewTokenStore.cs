namespace kraftvaerk.umbraco.headless.preview.Backend.Services;

/// <summary>
/// Issues and validates the tokens used by the headless preview handshake:
/// <list type="number">
/// <item>a short-lived, single-use handshake <em>secret</em> bound to a backoffice user, put in the iframe URL;</item>
/// <item>a longer-lived <em>preview key</em> the frontend gets in exchange and sends as <c>X-UMB-PREVIEW</c>
/// when calling the Delivery API in preview mode.</item>
/// </list>
/// </summary>
public interface IPreviewTokenStore
{
    /// <summary>Creates a new handshake secret for the user, replacing any previous one.</summary>
    Guid IssueHandshakeSecret(string backofficeUserId);

    /// <summary>
    /// Exchanges a handshake secret for a preview key. The secret is consumed on success.
    /// Returns <c>null</c> when there is no secret for the user (expired / never issued / already used)
    /// or the secret does not match.
    /// </summary>
    Guid? ExchangeHandshakeSecret(string backofficeUserId, string? secret);

    /// <summary>Validates and consumes a preview key. Returns <c>true</c> when the key was valid.</summary>
    bool TryConsumePreviewKey(Guid previewKey);
}
