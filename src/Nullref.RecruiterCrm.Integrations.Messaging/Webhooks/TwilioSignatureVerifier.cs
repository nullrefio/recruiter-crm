using System.Security.Cryptography;
using System.Text;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

/// <summary>
/// Checks the <c>X-Twilio-Signature</c> header of a Twilio webhook (decision D8): the base64 HMAC-SHA1, keyed by
/// the account auth token, of the full URL Twilio called followed by every POST parameter as <c>name</c> + <c>value</c> in
/// ascending name order.
/// </summary>
/// <remarks>
/// <para>
/// <b>The URL is the one Twilio called, not the one this server sees.</b> Behind a proxy or load balancer the request URL the
/// application sees can differ in scheme, host or port, so the caller passes the exact public URL from settings
/// (<c>Messaging:Twilio:InboundUrl</c> / <c>StatusCallbackUrl</c>) and never builds it from the request. A mismatch fails closed.
/// </para>
/// <para>
/// <b>Status: the algorithm reproduces the example in Twilio's own security documentation</b> (URL
/// <c>https://mycompany.com/myapp.php?foo=1&amp;bar=2</c>, token <c>12345</c>, signature <c>GvWf1cFY/Q7PnoempGyD5oXAezc=</c>), which is
/// the vector in the unit test; it has never been run against a live Twilio account. SHA-1 is Twilio's choice, not ours.
/// </para>
/// <para>The comparison is constant-time. Nothing here throws: any missing input is "not valid".</para>
/// </remarks>
public static class TwilioSignatureVerifier
{
    public const string HeaderName = "X-Twilio-Signature";

    /// <summary>The signature Twilio would send for this URL and form, base64.</summary>
    public static string Compute(string authToken, string url, IEnumerable<KeyValuePair<string, string>> form)
    {
        var builder = new StringBuilder(url);

        // Ordinal (byte) order by name, then by value for a name that repeats: the order Twilio's own libraries use.
        foreach (var pair in form.OrderBy(x => x.Key, StringComparer.Ordinal).ThenBy(x => x.Value, StringComparer.Ordinal))
            builder.Append(pair.Key).Append(pair.Value);

#pragma warning disable CA5350 // HMAC-SHA1 is what Twilio signs with; there is no other choice for this check.
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(authToken));
#pragma warning restore CA5350
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    /// <summary>True only when <paramref name="signature"/> is exactly what Twilio would have sent for this token, URL and form.</summary>
    public static bool Verify(string? authToken, string? url, IEnumerable<KeyValuePair<string, string>>? form, string? signature)
    {
        if (string.IsNullOrEmpty(authToken) || string.IsNullOrWhiteSpace(url) || form is null || string.IsNullOrWhiteSpace(signature))
            return false;

        var expected = Encoding.ASCII.GetBytes(Compute(authToken, url, form));
        var given = Encoding.UTF8.GetBytes(signature.Trim());

        // FixedTimeEquals is false for different lengths without comparing contents, and constant-time for equal lengths.
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }
}
