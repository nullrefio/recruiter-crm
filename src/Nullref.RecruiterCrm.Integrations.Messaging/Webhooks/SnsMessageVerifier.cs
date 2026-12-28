using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

/// <summary>
/// A message from Amazon SNS whose signature has been checked (or has not: see <see cref="IsValid"/>). Our own shape, not the
/// wire model: <see cref="Message"/> is the payload SNS carries (for SES, a JSON event).
/// </summary>
public sealed class SnsVerification
{
    public bool IsValid { get; init; }

    /// <summary>Why it was refused. For the log only; never returned to the caller and never contains the message.</summary>
    public string FailureReason { get; init; } = string.Empty;

    /// <summary><c>Notification</c>, <c>SubscriptionConfirmation</c> or <c>UnsubscribeConfirmation</c>.</summary>
    public string Type { get; init; } = string.Empty;

    public string MessageId { get; init; } = string.Empty;

    public string TopicArn { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    /// <summary>Set on a confirmation only. Contains a token, so it is not logged.</summary>
    public string? SubscribeUrl { get; init; }

    public static SnsVerification Invalid(string reason) => new() { IsValid = false, FailureReason = reason };
}

public interface ISnsMessageVerifier
{
    /// <summary>
    /// Verifies an SNS message exactly as AWS documents: the topic must be the expected one, the certificate address must be https
    /// on an SNS host, and the signature over the canonical string for the message's <c>Type</c> must verify (signature version 1 =
    /// RSA-SHA1, 2 = RSA-SHA256). Never throws; anything wrong is <see cref="SnsVerification.Invalid"/>.
    /// </summary>
    /// <param name="rawBody">The request body, a JSON document.</param>
    /// <param name="expectedTopicArn">The one topic this system listens to; a message for any other topic is refused.</param>
    Task<SnsVerification> Verify(string? rawBody, string? expectedTopicArn);
}

/// <summary>
/// <b>Status: written from AWS's documented signature scheme (verifying the signatures of Amazon SNS messages), never run against
/// a real SNS topic.</b> The certificate chain is not validated to a root: trust rests on the https connection to an
/// <c>sns.{region}.amazonaws.com</c> host, as in AWS's own validator libraries.
/// </summary>
/// <remarks>
/// The string to sign is <c>Name\nValue\n</c> for each field, in alphabetical order. For a <c>Notification</c>: Message, MessageId,
/// Subject (only if present), Timestamp, TopicArn, Type. For a <c>SubscriptionConfirmation</c> or <c>UnsubscribeConfirmation</c>:
/// Message, MessageId, SubscribeURL, Timestamp, Token, TopicArn, Type.
/// </remarks>
public sealed class SnsMessageVerifier : ISnsMessageVerifier
{
    /// <summary>SNS messages are at most 256 KB; anything larger is not one.</summary>
    public const int MaxBodyLength = 262144 + 4096;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = false };

    private readonly ISnsCertificateProvider _certificates;

    public SnsMessageVerifier(ISnsCertificateProvider certificates)
    {
        _certificates = certificates ?? throw new ArgumentNullException(nameof(certificates));
    }

    public async Task<SnsVerification> Verify(string? rawBody, string? expectedTopicArn)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(expectedTopicArn))
                return SnsVerification.Invalid("No SNS topic is configured.");

            if (string.IsNullOrWhiteSpace(rawBody) || rawBody.Length > MaxBodyLength)
                return SnsVerification.Invalid("The body is empty or too large.");

            var message = Deserialize(rawBody);
            if (message is null)
                return SnsVerification.Invalid("The body is not an SNS message.");

            var isConfirmation = message.Type is "SubscriptionConfirmation" or "UnsubscribeConfirmation";
            if (message.Type != "Notification" && !isConfirmation)
                return SnsVerification.Invalid("Unknown message type.");

            if (Blank(message.MessageId) || Blank(message.TopicArn) || Blank(message.Timestamp) || message.Message is null
                || Blank(message.Signature) || Blank(message.SignatureVersion) || Blank(message.SigningCertUrl))
                return SnsVerification.Invalid("A required field is missing.");

            if (isConfirmation && (Blank(message.SubscribeUrl) || Blank(message.Token)))
                return SnsVerification.Invalid("A confirmation without its address or token.");

            // The topic first: a caller who does not know our topic cannot make us fetch anything.
            if (!string.Equals(message.TopicArn, expectedTopicArn, StringComparison.Ordinal))
                return SnsVerification.Invalid("The message is for another topic.");

            var hash = message.SignatureVersion switch
            {
                "1" => HashAlgorithmName.SHA1,
                "2" => HashAlgorithmName.SHA256,
                _ => default,
            };
            if (hash == default)
                return SnsVerification.Invalid("Unsupported signature version.");

            if (!SnsUrls.IsTrustedCertificateUrl(message.SigningCertUrl))
                return SnsVerification.Invalid("The certificate address is not https on an SNS host.");

            byte[] signature;
            try
            {
                signature = Convert.FromBase64String(message.Signature!);
            }
            catch (FormatException)
            {
                return SnsVerification.Invalid("The signature is not base64.");
            }

            var certificate = await _certificates.Get(message.SigningCertUrl!);
            if (certificate is null)
                return SnsVerification.Invalid("The signing certificate could not be fetched or is not usable.");

            using var rsa = certificate.GetRSAPublicKey();
            if (rsa is null)
                return SnsVerification.Invalid("The certificate has no RSA key.");

            var data = Encoding.UTF8.GetBytes(StringToSign(message));
            if (!rsa.VerifyData(data, signature, hash, RSASignaturePadding.Pkcs1))
                return SnsVerification.Invalid("The signature does not match.");

            return new SnsVerification
            {
                IsValid = true,
                Type = message.Type!,
                MessageId = message.MessageId!,
                TopicArn = message.TopicArn!,
                Message = message.Message,
                SubscribeUrl = isConfirmation ? message.SubscribeUrl : null,
            };
        }
        catch (Exception exception)
        {
            // Fail closed: whatever went wrong, the message is not trusted. The caller logs the reason (a type name, never the message).
            return SnsVerification.Invalid($"Verification failed ({exception.GetType().Name}).");
        }
    }

    /// <summary>The canonical string AWS signs. Public so a test can sign it; not for use elsewhere.</summary>
    internal static string StringToSign(SnsWireMessage message)
    {
        var builder = new StringBuilder();
        void Add(string name, string? value) => builder.Append(name).Append('\n').Append(value).Append('\n');

        if (message.Type == "Notification")
        {
            Add("Message", message.Message);
            Add("MessageId", message.MessageId);
            if (message.Subject is not null)
                Add("Subject", message.Subject);
            Add("Timestamp", message.Timestamp);
            Add("TopicArn", message.TopicArn);
            Add("Type", message.Type);
        }
        else
        {
            Add("Message", message.Message);
            Add("MessageId", message.MessageId);
            Add("SubscribeURL", message.SubscribeUrl);
            Add("Timestamp", message.Timestamp);
            Add("Token", message.Token);
            Add("TopicArn", message.TopicArn);
            Add("Type", message.Type);
        }

        return builder.ToString();
    }

    private static SnsWireMessage? Deserialize(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<SnsWireMessage>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool Blank(string? value) => string.IsNullOrWhiteSpace(value);
}

// External wire model (standards.md section 22): SNS's own field names, nullable because any of them may be absent. Internal to
// this assembly; Services.Core sees SnsVerification instead.
internal sealed class SnsWireMessage
{
    [JsonPropertyName("Type")] public string? Type { get; set; }
    [JsonPropertyName("MessageId")] public string? MessageId { get; set; }
    [JsonPropertyName("Token")] public string? Token { get; set; }
    [JsonPropertyName("TopicArn")] public string? TopicArn { get; set; }
    [JsonPropertyName("Subject")] public string? Subject { get; set; }
    [JsonPropertyName("Message")] public string? Message { get; set; }
    [JsonPropertyName("SubscribeURL")] public string? SubscribeUrl { get; set; }
    [JsonPropertyName("Timestamp")] public string? Timestamp { get; set; }
    [JsonPropertyName("SignatureVersion")] public string? SignatureVersion { get; set; }
    [JsonPropertyName("Signature")] public string? Signature { get; set; }
    [JsonPropertyName("SigningCertURL")] public string? SigningCertUrl { get; set; }
}
