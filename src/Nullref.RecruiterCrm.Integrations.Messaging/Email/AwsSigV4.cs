using System.Security.Cryptography;
using System.Text;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Email;

/// <summary>What <see cref="AwsSigV4.Sign"/> produces: the two headers a signed request must carry.</summary>
/// <param name="AmzDate">Value of the <c>x-amz-date</c> header, <c>yyyyMMddTHHmmssZ</c>.</param>
/// <param name="Authorization">Value of the <c>Authorization</c> header.</param>
public sealed record AwsSignature(string AmzDate, string Authorization);

/// <summary>
/// AWS Signature Version 4 request signing, for the one call this system makes to Amazon SES. Pure functions over strings and
/// bytes (no clock, no network), so it can be tested without AWS.
/// </summary>
/// <remarks>
/// <para>
/// Steps: build the canonical request (method, canonical path, canonical query, canonical headers, signed header names,
/// SHA-256 of the payload); hash it into the string to sign with the credential scope
/// <c>{yyyyMMdd}/{region}/{service}/aws4_request</c>; derive the signing key by chaining HMAC-SHA256 over
/// <c>"AWS4" + secret</c>, the date, the region, the service and <c>"aws4_request"</c>; sign.
/// </para>
/// <para>
/// <b>Status: written from the published algorithm and checked only against a test vector recalled from memory</b>
/// (<c>AwsSigV4Tests</c>, the "get-vanilla" case from AWS's signature test suite). Not yet used against real AWS. If that
/// test fails, compare it with AWS's documentation before suspecting this code.
/// </para>
/// <para>
/// Signed headers are <c>host</c>, <c>x-amz-date</c> and whatever the caller passes in <c>extraHeaders</c> (lower-case names).
/// Non-S3 services double-encode the path; the SES path has nothing to encode so that is moot here but implemented.
/// </para>
/// </remarks>
public static class AwsSigV4
{
    private const string Algorithm = "AWS4-HMAC-SHA256";

    /// <param name="method">HTTP method, for example <c>POST</c>.</param>
    /// <param name="uri">The absolute request URI.</param>
    /// <param name="extraHeaders">Further headers to sign, such as <c>content-type</c> or <c>x-amz-security-token</c>. Names in lower case.</param>
    /// <param name="payload">The exact request body bytes (empty for none).</param>
    /// <param name="utcNow">The signing time.</param>
    public static AwsSignature Sign(
        string method,
        Uri uri,
        IReadOnlyDictionary<string, string> extraHeaders,
        byte[] payload,
        string accessKeyId,
        string secretAccessKey,
        string region,
        string service,
        DateTime utcNow)
    {
        var time = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var amzDate = time.ToString("yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture);
        var dateStamp = time.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

        var headers = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["host"] = HostHeader(uri),
            ["x-amz-date"] = amzDate,
        };
        foreach (var pair in extraHeaders)
            headers[pair.Key.ToLowerInvariant()] = pair.Value;

        var canonicalHeaders = new StringBuilder();
        foreach (var pair in headers)
            canonicalHeaders.Append(pair.Key).Append(':').Append(Collapse(pair.Value)).Append('\n');

        var signedHeaders = string.Join(';', headers.Keys);

        var canonicalRequest = string.Join(
            '\n',
            method.ToUpperInvariant(),
            CanonicalPath(uri),
            CanonicalQuery(uri),
            canonicalHeaders.ToString(),
            signedHeaders,
            Hex(SHA256.HashData(payload)));

        var scope = $"{dateStamp}/{region}/{service}/aws4_request";
        var stringToSign = string.Join(
            '\n',
            Algorithm,
            amzDate,
            scope,
            Hex(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest))));

        var signingKey = Hmac(Hmac(Hmac(Hmac(Encoding.UTF8.GetBytes("AWS4" + secretAccessKey), dateStamp), region), service), "aws4_request");
        var signature = Hex(Hmac(signingKey, stringToSign));

        return new AwsSignature(
            amzDate,
            $"{Algorithm} Credential={accessKeyId}/{scope}, SignedHeaders={signedHeaders}, Signature={signature}");
    }

    /// <summary>The value the <c>host</c> header will have: the host, plus the port only when it is not the scheme's default.</summary>
    internal static string HostHeader(Uri uri)
        => uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";

    internal static string CanonicalPath(Uri uri)
    {
        var path = uri.AbsolutePath;
        if (string.IsNullOrEmpty(path))
            return "/";

        // AbsolutePath is already percent-encoded once; every service but S3 encodes each segment a second time.
        return string.Join('/', path.Split('/').Select(UriEncode));
    }

    internal static string CanonicalQuery(Uri uri)
    {
        var query = uri.Query;
        if (string.IsNullOrEmpty(query) || query == "?")
            return string.Empty;

        var pairs = query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part =>
            {
                var index = part.IndexOf('=');
                var name = index < 0 ? part : part[..index];
                var value = index < 0 ? string.Empty : part[(index + 1)..];
                return (Name: UriEncode(Uri.UnescapeDataString(name)), Value: UriEncode(Uri.UnescapeDataString(value)));
            })
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .ThenBy(x => x.Value, StringComparer.Ordinal);

        return string.Join('&', pairs.Select(x => $"{x.Name}={x.Value}"));
    }

    /// <summary>RFC 3986 encoding as AWS defines it: unreserved characters stay, everything else is %XX of its UTF-8 bytes in upper case.</summary>
    internal static string UriEncode(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            var c = (char)b;
            if (b < 128 && (char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '~'))
                builder.Append(c);
            else
                builder.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    private static string Collapse(string value)
        => System.Text.RegularExpressions.Regex.Replace(value.Trim(), @"\s+", " ");

    private static byte[] Hmac(byte[] key, string data)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    private static string Hex(byte[] bytes)
        => Convert.ToHexString(bytes).ToLowerInvariant();
}
