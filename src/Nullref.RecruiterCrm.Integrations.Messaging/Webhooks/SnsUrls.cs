using System.Text.RegularExpressions;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

/// <summary>
/// Which addresses inside an SNS message this system will contact. An SNS message names the certificate to verify it with
/// (<c>SigningCertURL</c>) and, for a subscription confirmation, an address to call (<c>SubscribeURL</c>); both come from the
/// sender, so neither is followed unless it is <c>https</c> on a genuine SNS host.
/// </summary>
/// <remarks>
/// The accepted host is <c>sns.{region}.amazonaws.com</c> (or the <c>.com.cn</c> form), the pattern AWS documents for SNS
/// endpoints; that is stricter than "any <c>amazonaws.com</c> host", which would include buckets anybody can create. The default
/// port only, no user information, no fragment. A certificate address must also end in <c>.pem</c>.
/// </remarks>
public static class SnsUrls
{
    private static readonly Regex SnsHost = new(
        @"^sns\.[a-z0-9-]{3,}\.amazonaws\.com(\.cn)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool IsTrustedCertificateUrl(string? url)
        => TryTrusted(url, out var uri) && uri.AbsolutePath.EndsWith(".pem", StringComparison.OrdinalIgnoreCase);

    public static bool IsTrustedSubscribeUrl(string? url)
        => TryTrusted(url, out _);

    private static bool TryTrusted(string? url, out Uri uri)
    {
        uri = null!;
        if (string.IsNullOrWhiteSpace(url) || url.Length > 2048 || !Uri.TryCreate(url, UriKind.Absolute, out var parsed))
            return false;

        if (parsed.Scheme != Uri.UriSchemeHttps
            || !parsed.IsDefaultPort
            || !string.IsNullOrEmpty(parsed.UserInfo)
            || !string.IsNullOrEmpty(parsed.Fragment)
            || !SnsHost.IsMatch(parsed.Host))
            return false;

        uri = parsed;
        return true;
    }
}
