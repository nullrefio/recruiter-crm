using System.Collections.Concurrent;
using System.Security.Cryptography.X509Certificates;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

public interface ISnsCertificateProvider
{
    /// <summary>The certificate at an SNS signing-certificate address, or null when the address is not trusted, the fetch fails or the certificate is unusable. Never throws.</summary>
    Task<X509Certificate2?> Get(string signingCertUrl);
}

/// <summary>
/// Fetches (and briefly caches) the certificates SNS signs with. A singleton: the cache is shared by every request.
/// </summary>
/// <remarks>
/// <para>
/// Only an address <see cref="SnsUrls.IsTrustedCertificateUrl"/> accepts is ever fetched, with the named <c>sns</c> HTTP client
/// (redirects off, 30-second timeout, set in <c>MessagingInstaller</c>). The answer is capped at 32 KB, must be a PEM certificate
/// and must be within its validity dates. Entries live six hours and there are at most 16, so a stream of different (but
/// trusted-host) addresses cannot grow memory.
/// </para>
/// <para>Never run against AWS.</para>
/// </remarks>
public sealed class SnsCertificateProvider : LoggerContainer, ISnsCertificateProvider
{
    public const string HttpClientName = "sns";

    private const int MaxPemLength = 32 * 1024;
    private const int MaxEntries = 16;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(6);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ConcurrentDictionary<string, (X509Certificate2 Certificate, DateTimeOffset FetchedAt)> _cache = new(StringComparer.Ordinal);

    public SnsCertificateProvider(ILoggerFactory loggerFactory, IHttpClientFactory httpClientFactory)
        : base(loggerFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public async Task<X509Certificate2?> Get(string signingCertUrl)
    {
        if (!SnsUrls.IsTrustedCertificateUrl(signingCertUrl))
            return null;

        var now = DateTimeOffset.UtcNow;
        if (_cache.TryGetValue(signingCertUrl, out var cached) && now - cached.FetchedAt < CacheFor && IsValidAt(cached.Certificate, now))
            return cached.Certificate;

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(signingCertUrl);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("The SNS signing certificate could not be fetched (status {Status})", (int)response.StatusCode);
                return null;
            }

            if (response.Content.Headers.ContentLength is > MaxPemLength)
                return null;

            var pem = await response.Content.ReadAsStringAsync();
            if (pem.Length is 0 or > MaxPemLength)
                return null;

            var certificate = X509Certificate2.CreateFromPem(pem);
            if (!IsValidAt(certificate, now))
            {
                _logger.LogWarning("The SNS signing certificate is outside its validity dates");
                return null;
            }

            if (_cache.Count >= MaxEntries)
                _cache.Clear();
            _cache[signingCertUrl] = (certificate, now);
            return certificate;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "The SNS signing certificate could not be read");
            return null;
        }
    }

    private static bool IsValidAt(X509Certificate2 certificate, DateTimeOffset at)
        => certificate.NotBefore.ToUniversalTime() <= at && at <= certificate.NotAfter.ToUniversalTime();
}
