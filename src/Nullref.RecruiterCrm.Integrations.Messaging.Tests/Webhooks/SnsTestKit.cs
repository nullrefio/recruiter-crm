using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

/// <summary>
/// A throwaway RSA key and self-signed certificate that stand in for SNS's signing certificate, and a builder of SNS messages
/// signed with it the way AWS documents (canonical string, RSA PKCS#1 v1.5, SHA-1 for version 1 and SHA-256 for version 2).
/// </summary>
internal sealed class SnsTestKit : IDisposable
{
    public const string Topic = "arn:aws:sns:us-east-1:123456789012:crm-email";
    public const string CertUrl = "https://sns.us-east-1.amazonaws.com/SimpleNotificationService-test.pem";

    private readonly RSA _rsa;

    public SnsTestKit()
    {
        _rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=sns.test", _rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    public X509Certificate2 Certificate { get; }

    public string Pem => Certificate.ExportCertificatePem();

    public string Notification(string message, string? subject = null, string version = "1", string? topic = null, string? certUrl = null)
        => Build(new SnsWireMessage
        {
            Type = "Notification",
            MessageId = Guid.NewGuid().ToString(),
            TopicArn = topic ?? Topic,
            Subject = subject,
            Message = message,
            Timestamp = "2026-10-24T10:00:00.000Z",
            SignatureVersion = version,
            SigningCertUrl = certUrl ?? CertUrl,
        });

    public string SubscriptionConfirmation(string version = "1", string? topic = null, string? subscribeUrl = null)
        => Build(new SnsWireMessage
        {
            Type = "SubscriptionConfirmation",
            MessageId = Guid.NewGuid().ToString(),
            TopicArn = topic ?? Topic,
            Message = "You have chosen to subscribe to the topic.",
            Token = "token-123",
            SubscribeUrl = subscribeUrl ?? "https://sns.us-east-1.amazonaws.com/?Action=ConfirmSubscription&TopicArn=x&Token=token-123",
            Timestamp = "2026-10-24T10:00:00.000Z",
            SignatureVersion = version,
            SigningCertUrl = CertUrl,
        });

    /// <summary>Signs the message with the kit's key and serialises it.</summary>
    public string Build(SnsWireMessage message)
    {
        var hash = message.SignatureVersion == "2" ? HashAlgorithmName.SHA256 : HashAlgorithmName.SHA1;
        var data = System.Text.Encoding.UTF8.GetBytes(SnsMessageVerifier.StringToSign(message));
        message.Signature = Convert.ToBase64String(_rsa.SignData(data, hash, RSASignaturePadding.Pkcs1));
        return JsonSerializer.Serialize(message);
    }

    /// <summary>Changes one field of an already-signed message without re-signing it.</summary>
    public static string Tamper(string signedJson, string field, string newValue)
    {
        var dictionary = JsonSerializer.Deserialize<Dictionary<string, string?>>(signedJson)!;
        dictionary[field] = newValue;
        return JsonSerializer.Serialize(dictionary);
    }

    public void Dispose()
    {
        Certificate.Dispose();
        _rsa.Dispose();
    }
}

internal sealed class FakeCertificateProvider : ISnsCertificateProvider
{
    private readonly X509Certificate2? _certificate;

    public FakeCertificateProvider(X509Certificate2? certificate) => _certificate = certificate;

    public List<string> Requested { get; } = [];

    public Task<X509Certificate2?> Get(string signingCertUrl)
    {
        Requested.Add(signingCertUrl);
        return Task.FromResult(SnsUrls.IsTrustedCertificateUrl(signingCertUrl) ? _certificate : null);
    }
}
