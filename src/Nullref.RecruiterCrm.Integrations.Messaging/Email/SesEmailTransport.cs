using System.Net.Http.Headers;
using System.Text.Json;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Email;

/// <summary>
/// Sends a plain-text email through Amazon SES v2 (<c>POST https://email.{region}.amazonaws.com/v2/email/outbound-emails</c>)
/// with <see cref="HttpClient"/> and <see cref="AwsSigV4"/> signing, so no AWS package is added to the build.
/// </summary>
/// <remarks>
/// <para>
/// <b>Status: REAL CODE, NEVER RUN AGAINST AWS.</b> The signer is checked against one recalled test vector and the request
/// shape is written from general knowledge of the SES v2 API. Three things are specifically unverified: the exact JSON shape
/// (in particular the <c>Content.Simple.Headers</c> list that carries <c>List-Unsubscribe</c>), the error header
/// <c>x-amzn-ErrorType</c>, and that the account is out of the SES sandbox with a verified sender. A wrong guess makes SES
/// answer 400, which comes back as a <see cref="SendResult.Failure"/> and pauses the enrolment after three tries; it cannot send
/// to anyone it should not.
/// </para>
/// <para>
/// Missing credentials give <c>NotConfigured</c> without any network call. Never throws; never logs the recipient, the body or
/// a key.
/// </para>
/// </remarks>
public sealed class SesEmailTransport : LoggerContainer, IEmailTransport
{
    public const string ProviderName = "SES";
    public const string HttpClientName = "ses";
    private const string ServiceName = "ses";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MessagingSettings _settings;
    private readonly Func<DateTime> _utcNow;

    public SesEmailTransport(ILoggerFactory loggerFactory, IHttpClientFactory httpClientFactory, MessagingSettings settings)
        : this(loggerFactory, httpClientFactory, settings, () => DateTime.UtcNow)
    {
    }

    /// <summary>For tests: the signing clock is supplied.</summary>
    internal SesEmailTransport(ILoggerFactory loggerFactory, IHttpClientFactory httpClientFactory, MessagingSettings settings, Func<DateTime> utcNow)
        : base(loggerFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
    }

    public string Name => ProviderName;

    public bool IsConfigured => _settings.Email.IsConfigured;

    public async Task<SendResult> Send(OutboundMessage message)
    {
        var email = _settings.Email;
        if (!email.IsConfigured)
            return SendResult.Failure("NotConfigured", "Email is not configured. Set Messaging:Email:AccessKeyId, SecretAccessKey and FromAddress.");

        try
        {
            var body = JsonSerializer.SerializeToUtf8Bytes(ToRequest(message, email));
            var endpoint = string.IsNullOrWhiteSpace(email.EndpointOverride)
                ? $"https://email.{email.Region}.amazonaws.com"
                : email.EndpointOverride.TrimEnd('/');
            var uri = new Uri($"{endpoint}/v2/email/outbound-emails");

            var signedExtra = new Dictionary<string, string> { ["content-type"] = "application/json" };
            if (!string.IsNullOrWhiteSpace(email.SessionToken))
                signedExtra["x-amz-security-token"] = email.SessionToken;

            var signature = AwsSigV4.Sign("POST", uri, signedExtra, body, email.AccessKeyId, email.SecretAccessKey, email.Region, ServiceName, _utcNow());

            using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            request.Headers.TryAddWithoutValidation("x-amz-date", signature.AmzDate);
            request.Headers.TryAddWithoutValidation("Authorization", signature.Authorization);
            if (signedExtra.TryGetValue("x-amz-security-token", out var token))
                request.Headers.TryAddWithoutValidation("x-amz-security-token", token);

            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                var ok = TryParse<SesSendEmailResponse>(text);
                if (string.IsNullOrWhiteSpace(ok?.MessageId))
                    return SendResult.Failure("BadResponse", "SES answered with success but no message id.");

                _logger.LogInformation("SES accepted message {MessageId} as {ProviderMessageId}", message.MessageId, ok.MessageId);
                return SendResult.Success(ok.MessageId);
            }

            var error = TryParse<SesErrorResponse>(text);
            var code = ErrorCode(response, error);
            var detail = FirstNonBlank(error?.Message, error?.MessageUpper) ?? $"SES answered {(int)response.StatusCode}.";

            _logger.LogWarning("SES rejected message {MessageId}: {ErrorCode}", message.MessageId, code);
            return SendResult.Failure(code, detail);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "SES send failed for message {MessageId}", message.MessageId);
            return SendResult.Failure("Exception", $"SES could not be reached ({exception.GetType().Name}).");
        }
    }

    internal static SesSendEmailRequest ToRequest(OutboundMessage message, EmailSettings email)
    {
        var simple = new SesSimpleMessage
        {
            Subject = new SesText { Data = message.Subject ?? string.Empty },
            Body = new SesBody { Text = new SesText { Data = message.Body } },
        };

        if (!string.IsNullOrWhiteSpace(message.UnsubscribeUrl))
        {
            simple.Headers =
            [
                new SesHeader { Name = "List-Unsubscribe", Value = $"<{message.UnsubscribeUrl}>" },
                new SesHeader { Name = "List-Unsubscribe-Post", Value = "List-Unsubscribe=One-Click" },
            ];
        }

        return new SesSendEmailRequest
        {
            FromEmailAddress = email.FromAddress,
            Destination = new SesDestination { ToAddresses = [message.To] },
            Content = new SesContent { Simple = simple },
            ConfigurationSetName = string.IsNullOrWhiteSpace(email.ConfigurationSetName) ? null : email.ConfigurationSetName,
        };
    }

    private static string ErrorCode(HttpResponseMessage response, SesErrorResponse? error)
    {
        if (response.Headers.TryGetValues("x-amzn-ErrorType", out var values))
        {
            // The header looks like "MessageRejected:http://internal.amazon.com/..." ; the part before the colon is the code.
            var first = values.FirstOrDefault();
            var code = first?.Split(':')[0].Trim();
            if (!string.IsNullOrWhiteSpace(code))
                return code.Length > 50 ? code[..50] : code;
        }

        if (!string.IsNullOrWhiteSpace(error?.Type))
        {
            var type = error.Type.Split('#').Last();
            return type.Length > 50 ? type[..50] : type;
        }

        return $"Http{(int)response.StatusCode}";
    }

    private static string? FirstNonBlank(params string?[] values)
        => values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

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
