using Microsoft.Extensions.Configuration;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// Bound by hand from the <c>Messaging</c> configuration section (decision D9 and step 9). One singleton instance is
/// read at start-up, so changing a kill switch means changing the setting or environment variable and restarting.
/// </summary>
/// <remarks>
/// <para>
/// <b>The kill switches.</b> <see cref="SmsEnabled"/> and <see cref="EmailEnabled"/> are separate and both default to
/// false. They are parsed strictly: only the text <c>true</c> (any case) switches one on, so a typo, an empty value or a
/// missing key leaves it off. <b>Off does not mean "nothing is recorded"</b>: it means the log-only sender handles the
/// channel, so the message is written to the outbox with provider <c>LogOnly</c> and nothing leaves the system. On means
/// the real provider is used, and a provider that is not configured fails every message loudly rather than falling back.
/// </para>
/// <para>
/// Environment variables use the double-underscore form (<c>Messaging__SmsEnabled</c>, <c>Messaging__Twilio__AuthToken</c>).
/// The secrets here (<see cref="TwilioSettings.AuthToken"/>, <see cref="EmailSettings.SecretAccessKey"/>,
/// <see cref="UnsubscribeSigningKey"/>) belong in the environment, never in a committed <c>appsettings.json</c>.
/// </para>
/// </remarks>
public class MessagingSettings
{
    public const string SectionName = "Messaging";

    /// <summary>Longest wait, in minutes, that <see cref="DispatchIntervalMinutes"/> may be set to.</summary>
    public const int MaxDispatchIntervalMinutes = 24 * 60;

    /// <summary>Most enrolments one dispatch run will examine, whatever the setting says.</summary>
    public const int MaxDispatchBatchSize = 1000;

    /// <summary>Highest per-minute limit the webhook and unsubscribe rate-limit settings may be set to.</summary>
    public const int MaxRateLimitPerMinute = 10000;

    /// <summary>D9: texts go out through Twilio. False (the default) means the log-only sender.</summary>
    public bool SmsEnabled { get; set; }

    /// <summary>D9: email goes out through the email provider. False (the default) means the log-only sender.</summary>
    public bool EmailEnabled { get; set; }

    /// <summary>The public address of the website, with no trailing slash, used to build the unsubscribe link in every email.</summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    /// <summary>The secret that signs unsubscribe links (see <see cref="UnsubscribeToken"/>). At least <see cref="UnsubscribeToken.MinKeyLength"/> characters.</summary>
    public string UnsubscribeSigningKey { get; set; } = string.Empty;

    /// <summary>The postal address printed in every email when the prospect's brand has none of its own.</summary>
    public string PostalAddress { get; set; } = string.Empty;

    /// <summary>How often the recurring job runs <c>DispatchDueSteps</c>. Default 5 (decision D7).</summary>
    public int DispatchIntervalMinutes { get; set; } = 5;

    /// <summary>Most enrolments examined in one run. Default 100.</summary>
    public int DispatchBatchSize { get; set; } = 100;

    /// <summary>
    /// Requests per minute, per caller address, that the anonymous provider webhook endpoints (<c>webhooks</c> rate-limit policy,
    /// step 10) accept before answering 429. Default 120. The policy itself is built by the host from this number.
    /// </summary>
    public int WebhookRateLimitPerMinute { get; set; } = 120;

    /// <summary>Requests per minute, per caller address, for the anonymous unsubscribe endpoint (<c>unsubscribe</c> policy). Default 30.</summary>
    public int UnsubscribeRateLimitPerMinute { get; set; } = 30;

    public TwilioSettings Twilio { get; set; } = new();

    public EmailSettings Email { get; set; } = new();

    /// <summary>True when an email can carry a working unsubscribe link: a base address and a usable signing key are set.</summary>
    public bool CanBuildUnsubscribeLink
        => !string.IsNullOrWhiteSpace(PublicBaseUrl) && UnsubscribeSigningKey.Length >= UnsubscribeToken.MinKeyLength;

    /// <summary>Reads the <c>Messaging</c> section. Never throws: anything missing or malformed keeps its safe default.</summary>
    public static MessagingSettings FromConfiguration(IConfiguration configuration)
    {
        var s = new MessagingSettings();
        if (configuration is null)
            return s;

        string? Get(string key) => configuration[$"{SectionName}:{key}"];

        s.SmsEnabled = Strict(Get("SmsEnabled"));
        s.EmailEnabled = Strict(Get("EmailEnabled"));
        s.PublicBaseUrl = (Get("PublicBaseUrl") ?? string.Empty).Trim().TrimEnd('/');
        s.UnsubscribeSigningKey = Get("UnsubscribeSigningKey") ?? string.Empty;
        s.PostalAddress = (Get("PostalAddress") ?? string.Empty).Trim();
        s.DispatchIntervalMinutes = Bounded(Get("DispatchIntervalMinutes"), 5, 1, MaxDispatchIntervalMinutes);
        s.DispatchBatchSize = Bounded(Get("DispatchBatchSize"), 100, 1, MaxDispatchBatchSize);
        s.WebhookRateLimitPerMinute = Bounded(Get("WebhookRateLimitPerMinute"), 120, 1, MaxRateLimitPerMinute);
        s.UnsubscribeRateLimitPerMinute = Bounded(Get("UnsubscribeRateLimitPerMinute"), 30, 1, MaxRateLimitPerMinute);

        s.Twilio.AccountSid = (Get("Twilio:AccountSid") ?? string.Empty).Trim();
        s.Twilio.AuthToken = Get("Twilio:AuthToken") ?? string.Empty;
        s.Twilio.FromNumber = (Get("Twilio:FromNumber") ?? string.Empty).Trim();
        s.Twilio.MessagingServiceSid = (Get("Twilio:MessagingServiceSid") ?? string.Empty).Trim();
        s.Twilio.StatusCallbackUrl = (Get("Twilio:StatusCallbackUrl") ?? string.Empty).Trim();
        s.Twilio.InboundUrl = (Get("Twilio:InboundUrl") ?? string.Empty).Trim();
        var twilioBase = (Get("Twilio:BaseUrl") ?? string.Empty).Trim().TrimEnd('/');
        if (twilioBase.Length > 0)
            s.Twilio.BaseUrl = twilioBase;

        s.Email.Region = FirstNonBlank(Get("Email:Region"), s.Email.Region);
        s.Email.AccessKeyId = (Get("Email:AccessKeyId") ?? string.Empty).Trim();
        s.Email.SecretAccessKey = Get("Email:SecretAccessKey") ?? string.Empty;
        s.Email.SessionToken = Get("Email:SessionToken") ?? string.Empty;
        s.Email.FromAddress = (Get("Email:FromAddress") ?? string.Empty).Trim();
        s.Email.ConfigurationSetName = (Get("Email:ConfigurationSetName") ?? string.Empty).Trim();
        s.Email.EndpointOverride = (Get("Email:EndpointOverride") ?? string.Empty).Trim().TrimEnd('/');
        s.Email.SnsTopicArn = (Get("Email:SnsTopicArn") ?? string.Empty).Trim();

        return s;
    }

    private static bool Strict(string? value)
        => string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    private static int Bounded(string? value, int fallback, int min, int max)
        => int.TryParse(value, out var parsed) ? Math.Clamp(parsed, min, max) : fallback;

    private static string FirstNonBlank(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

/// <summary>Twilio account details for SMS (<c>Messaging:Twilio</c>).</summary>
public class TwilioSettings
{
    public string AccountSid { get; set; } = string.Empty;

    /// <summary>A secret. Never logged, never returned from an endpoint.</summary>
    public string AuthToken { get; set; } = string.Empty;

    /// <summary>The E.164 number texts come from. Either this or <see cref="MessagingServiceSid"/> is needed.</summary>
    public string FromNumber { get; set; } = string.Empty;

    /// <summary>A Twilio Messaging Service (sender pool). Used instead of <see cref="FromNumber"/> when set.</summary>
    public string MessagingServiceSid { get; set; } = string.Empty;

    /// <summary>
    /// The exact public URL Twilio posts delivery status to, sent as <c>StatusCallback</c> with every text and used to <b>verify the
    /// <c>X-Twilio-Signature</c></b> of the callback. Twilio signs the full URL it called, so this must match character for character
    /// (scheme, host, port if any, path, query string); a proxy that rewrites the URL breaks verification, which then fails closed.
    /// Empty leaves delivery tracking off and makes the status endpoint refuse every request.
    /// </summary>
    public string StatusCallbackUrl { get; set; } = string.Empty;

    /// <summary>
    /// The exact public URL configured in Twilio for incoming messages (the number's or Messaging Service's "A message comes in"
    /// webhook). Used only to verify the signature of the reply endpoint, with the same exact-match rule as
    /// <see cref="StatusCallbackUrl"/>. Empty makes the reply endpoint refuse every request.
    /// </summary>
    public string InboundUrl { get; set; } = string.Empty;

    /// <summary>Overridable so a test can point the sender at a local stand-in.</summary>
    public string BaseUrl { get; set; } = "https://api.twilio.com";

    public bool IsConfigured
        => AccountSid.Length > 0
           && AuthToken.Length > 0
           && (FromNumber.Length > 0 || MessagingServiceSid.Length > 0);
}

/// <summary>Amazon SES details for email (<c>Messaging:Email</c>). Decision D3 assumed SES; the email transport is a seam.</summary>
public class EmailSettings
{
    public string Region { get; set; } = "us-east-1";

    public string AccessKeyId { get; set; } = string.Empty;

    /// <summary>A secret. Never logged, never returned from an endpoint.</summary>
    public string SecretAccessKey { get; set; } = string.Empty;

    /// <summary>Only for temporary credentials. Empty for a normal IAM user key.</summary>
    public string SessionToken { get; set; } = string.Empty;

    /// <summary>The verified sender address.</summary>
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>Optional SES configuration set (for delivery and bounce events).</summary>
    public string ConfigurationSetName { get; set; } = string.Empty;

    /// <summary>
    /// The ARN of the one SNS topic SES events (and, optionally, received mail) are published to. The webhook accepts a message
    /// only if it is genuinely signed by SNS <b>and</b> names this topic. Empty makes the endpoint refuse every request.
    /// </summary>
    public string SnsTopicArn { get; set; } = string.Empty;

    /// <summary>Replaces <c>https://email.{region}.amazonaws.com</c>; for a test stand-in.</summary>
    public string EndpointOverride { get; set; } = string.Empty;

    public bool IsConfigured
        => Region.Length > 0
           && AccessKeyId.Length > 0
           && SecretAccessKey.Length > 0
           && FromAddress.Length > 0;
}
