namespace Nullref.RecruiterCrm.Integrations.Hirehub.Services;

/// <summary>Builds a HireHub client from the settings as they are now.</summary>
public interface IHirehubClientFactory
{
    IHireHubIntegrationClient Create();
}

public sealed class HirehubClientFactory : IHirehubClientFactory
{
    public const string HttpClientName = "HireHubIntegration";

    /// <summary>
    /// The client refuses to be built without a token, but the integration is off until one is configured, so the host still has to
    /// start. The gateway checks <see cref="HirehubSettings.IsConfigured"/> before every call, so this never goes on the wire.
    /// </summary>
    internal const string UnconfiguredToken = "hirehub-not-configured";

    private readonly HirehubSettings _settings;
    private readonly IHttpClientFactory _httpClientFactory;

    public HirehubClientFactory(HirehubSettings settings, IHttpClientFactory httpClientFactory)
    {
        _settings = settings.ThrowIfArgumentNull();
        _httpClientFactory = httpClientFactory.ThrowIfArgumentNull();
    }

    public IHireHubIntegrationClient Create()
    {
        var baseUrl = Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out var parsed)
            ? parsed
            : new Uri(HirehubSettings.DefaultBaseUrl);
        var token = string.IsNullOrWhiteSpace(_settings.ApiToken) ? UnconfiguredToken : _settings.ApiToken;

        return new HireHubIntegrationClient(baseUrl, token, _httpClientFactory.CreateClient(HttpClientName), disposeHttpClient: false);
    }
}
