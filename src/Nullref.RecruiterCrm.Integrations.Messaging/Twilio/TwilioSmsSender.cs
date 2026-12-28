using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Twilio;

/// <summary>
/// Sends a text through Twilio's REST API with <see cref="HttpClient"/> (no Twilio package, so nothing unverifiable is added
/// to the build). Used only when <c>Messaging:SmsEnabled</c> is true; see <see cref="IMessageSenderSelector"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Status: written from general knowledge of the API, never run against Twilio.</b> The request is
/// <c>POST {BaseUrl}/2010-04-01/Accounts/{AccountSid}/Messages.json</c> with HTTP Basic auth (account sid and auth token) and a
/// form body of <c>To</c>, <c>Body</c> and either <c>From</c> or <c>MessagingServiceSid</c> (plus <c>StatusCallback</c> when
/// set). A 2xx answer carries <c>sid</c>; a 4xx or 5xx answer carries <c>code</c> and <c>message</c>. Real use also needs US A2P
/// 10DLC registration, which this proof of concept does not do.
/// </para>
/// <para>Never throws, never logs the recipient, the text or the auth token.</para>
/// </remarks>
public sealed class TwilioSmsSender : LoggerContainer, IMessageSender
{
    public const string ProviderName = "Twilio";
    public const string HttpClientName = "twilio";

    /// <summary>Twilio's own ceiling for one message body.</summary>
    public const int MaxBodyLength = 1600;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MessagingSettings _settings;

    public TwilioSmsSender(ILoggerFactory loggerFactory, IHttpClientFactory httpClientFactory, MessagingSettings settings)
        : base(loggerFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public string Name => ProviderName;

    public string FromAddress(ChannelConstants channel)
    {
        var twilio = _settings.Twilio;
        if (!string.IsNullOrWhiteSpace(twilio.FromNumber)) return twilio.FromNumber;
        if (!string.IsNullOrWhiteSpace(twilio.MessagingServiceSid)) return twilio.MessagingServiceSid;
        return "twilio";
    }

    public async Task<SendResult> Send(OutboundMessage message)
    {
        if (message is null)
            return SendResult.Failure("BadRequest", "No message was given.");

        if (message.Channel != ChannelConstants.Sms)
            return SendResult.Failure("WrongChannel", "The Twilio sender only sends text messages.");

        var twilio = _settings.Twilio;
        if (!twilio.IsConfigured)
            return SendResult.Failure("NotConfigured", "Twilio is not configured. Set Messaging:Twilio:AccountSid, AuthToken and a FromNumber or MessagingServiceSid.");

        if (string.IsNullOrWhiteSpace(message.To) || string.IsNullOrWhiteSpace(message.Body))
            return SendResult.Failure("BadRequest", "A text needs a recipient and a body.");

        if (message.Body.Length > MaxBodyLength)
            return SendResult.Failure("BodyTooLong", $"A text can be at most {MaxBodyLength} characters.");

        try
        {
            var form = new List<KeyValuePair<string, string>>
            {
                new("To", message.To),
                new("Body", message.Body),
            };

            if (!string.IsNullOrWhiteSpace(twilio.MessagingServiceSid))
                form.Add(new("MessagingServiceSid", twilio.MessagingServiceSid));
            else
                form.Add(new("From", twilio.FromNumber));

            if (!string.IsNullOrWhiteSpace(twilio.StatusCallbackUrl))
                form.Add(new("StatusCallback", twilio.StatusCallbackUrl));

            var url = $"{twilio.BaseUrl.TrimEnd('/')}/2010-04-01/Accounts/{Uri.EscapeDataString(twilio.AccountSid)}/Messages.json";

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new FormUrlEncodedContent(form),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{twilio.AccountSid}:{twilio.AuthToken}")));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                var ok = TryParse<TwilioMessageResponse>(text);
                if (string.IsNullOrWhiteSpace(ok?.Sid))
                    return SendResult.Failure("BadResponse", "Twilio answered with success but no message id.");

                _logger.LogInformation("Twilio accepted message {MessageId} as {ProviderMessageId}", message.MessageId, ok.Sid);
                return SendResult.Success(ok.Sid);
            }

            var error = TryParse<TwilioErrorResponse>(text);
            var code = error?.Code is { } c ? $"Twilio{c}" : $"Http{(int)response.StatusCode}";
            var detail = string.IsNullOrWhiteSpace(error?.Message) ? $"Twilio answered {(int)response.StatusCode}." : error!.Message!;

            _logger.LogWarning("Twilio rejected message {MessageId}: {ErrorCode}", message.MessageId, code);
            return SendResult.Failure(code, detail);
        }
        catch (Exception exception)
        {
            // The exception text is not stored: it can carry the request URL, and the caller only needs to know it failed.
            _logger.LogWarning(exception, "Twilio send failed for message {MessageId}", message.MessageId);
            return SendResult.Failure("Exception", $"Twilio could not be reached ({exception.GetType().Name}).");
        }
    }

    private static T? TryParse<T>(string text) where T : class
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? null : JsonSerializer.Deserialize<T>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
