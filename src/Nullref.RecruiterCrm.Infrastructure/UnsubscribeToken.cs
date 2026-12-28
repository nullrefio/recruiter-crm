using System.Security.Cryptography;
using System.Text;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// The signed token in an email's unsubscribe link (decision D5). It names one contact point and proves this system issued
/// it, so the public unsubscribe endpoint can act without a login and without trusting a guessable id.
/// </summary>
/// <remarks>
/// <para>
/// Format: <c>base64url(contact point id, 16 bytes) . base64url(HMAC-SHA256(key, "unsub:v1:" + id))</c>. The link is
/// <c>{PublicBaseUrl}/unsubscribe/{token}</c>; the website route and the endpoint behind it are step 10's.
/// </para>
/// <para>
/// <b>No expiry, on purpose.</b> An unsubscribe link in an old email must still work. The token cannot be used for anything
/// else: it only identifies the contact point to opt out. Changing the signing key invalidates every link already sent, so
/// treat the key as permanent once real email goes out.
/// </para>
/// </remarks>
public static class UnsubscribeToken
{
    /// <summary>The shortest signing key accepted (a 256-bit key as text is longer than this).</summary>
    public const int MinKeyLength = 32;

    private const string Purpose = "unsub:v1:";

    /// <summary>Makes the token for a contact point. Throws <see cref="ArgumentException"/> when the key is too short.</summary>
    public static string Create(string signingKey, Guid contactPointId)
    {
        RequireKey(signingKey);
        return $"{Base64Url(contactPointId.ToByteArray())}.{Base64Url(Mac(signingKey, contactPointId))}";
    }

    /// <summary>The full link for an email.</summary>
    public static string BuildUrl(string publicBaseUrl, string signingKey, Guid contactPointId)
        => $"{publicBaseUrl.TrimEnd('/')}/unsubscribe/{Create(signingKey, contactPointId)}";

    /// <summary>
    /// Checks a token and, when it is genuine, gives back the contact point it names. Compares in constant time. Never throws
    /// for a malformed token; it returns false.
    /// </summary>
    public static bool TryVerify(string signingKey, string? token, out Guid contactPointId)
    {
        contactPointId = Guid.Empty;

        if (string.IsNullOrEmpty(signingKey) || signingKey.Length < MinKeyLength || string.IsNullOrWhiteSpace(token))
            return false;

        var parts = token.Split('.');
        if (parts.Length != 2)
            return false;

        var idBytes = FromBase64Url(parts[0]);
        var macBytes = FromBase64Url(parts[1]);
        if (idBytes is not { Length: 16 } || macBytes is null)
            return false;

        var id = new Guid(idBytes);
        if (id == Guid.Empty)
            return false;

        if (!CryptographicOperations.FixedTimeEquals(macBytes, Mac(signingKey, id)))
            return false;

        contactPointId = id;
        return true;
    }

    private static byte[] Mac(string signingKey, Guid id)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(signingKey));
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(Purpose + id.ToString("N")));
    }

    private static void RequireKey(string signingKey)
    {
        if (string.IsNullOrEmpty(signingKey) || signingKey.Length < MinKeyLength)
            throw new ArgumentException($"The unsubscribe signing key must be at least {MinKeyLength} characters.", nameof(signingKey));
    }

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[]? FromBase64Url(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        try
        {
            return Convert.FromBase64String(s);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
