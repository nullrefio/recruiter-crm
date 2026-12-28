namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

public interface ISnsSubscriptionConfirmer
{
    /// <summary>
    /// Confirms an SNS subscription by calling the message's <c>SubscribeURL</c>. Only for a <b>verified</b>
    /// <c>SubscriptionConfirmation</c>; refuses anything else, and any address that is not https on an SNS host. True when SNS answered
    /// with a success status. Never throws.
    /// </summary>
    Task<bool> Confirm(SnsVerification verified);
}

/// <summary>Calls the confirmation address of a verified SNS subscription message. Never run against AWS.</summary>
public sealed class SnsSubscriptionConfirmer : LoggerContainer, ISnsSubscriptionConfirmer
{
    private readonly IHttpClientFactory _httpClientFactory;

    public SnsSubscriptionConfirmer(ILoggerFactory loggerFactory, IHttpClientFactory httpClientFactory)
        : base(loggerFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public async Task<bool> Confirm(SnsVerification verified)
    {
        if (verified is not { IsValid: true, Type: "SubscriptionConfirmation" } || !SnsUrls.IsTrustedSubscribeUrl(verified.SubscribeUrl))
            return false;

        try
        {
            var client = _httpClientFactory.CreateClient(SnsCertificateProvider.HttpClientName);
            using var response = await client.GetAsync(verified.SubscribeUrl);

            // The address carries a token, so it is not logged.
            _logger.LogInformation("SNS subscription confirmation answered {Status}", (int)response.StatusCode);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception)
        {
            // Only the type: an exception from the call can carry the address, and the address carries a token.
            _logger.LogWarning("SNS subscription confirmation failed ({ExceptionType})", exception.GetType().Name);
            return false;
        }
    }
}
