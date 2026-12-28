using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class SnsMessageVerifierTests : IDisposable
{
    private readonly SnsTestKit _kit = new();

    private SnsMessageVerifier Verifier(FakeCertificateProvider? provider = null)
        => new(provider ?? new FakeCertificateProvider(_kit.Certificate));

    public void Dispose() => _kit.Dispose();

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    public async Task Verify_AGenuineNotification_IsValidForBothSignatureVersions(string version)
    {
        var body = _kit.Notification("{\"eventType\":\"Delivery\"}", subject: "Amazon SES Email Event Notification", version: version);

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.True(result.IsValid, result.FailureReason);
        Assert.Equal("Notification", result.Type);
        Assert.Equal("{\"eventType\":\"Delivery\"}", result.Message);
        Assert.Equal(SnsTestKit.Topic, result.TopicArn);
        Assert.Null(result.SubscribeUrl);
    }

    [Fact]
    public async Task Verify_ANotificationWithNoSubject_IsValid()
    {
        var body = _kit.Notification("{\"eventType\":\"Send\"}", subject: null);

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.True(result.IsValid, result.FailureReason);
    }

    [Fact]
    public async Task Verify_ASubscriptionConfirmation_IsValidAndCarriesTheAddress()
    {
        var body = _kit.SubscriptionConfirmation();

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.True(result.IsValid, result.FailureReason);
        Assert.Equal("SubscriptionConfirmation", result.Type);
        Assert.StartsWith("https://sns.us-east-1.amazonaws.com/", result.SubscribeUrl);
    }

    [Theory]
    [InlineData("Message")]
    [InlineData("MessageId")]
    [InlineData("Timestamp")]
    [InlineData("Subject")]
    public async Task Verify_ATamperedSignedField_IsRejected(string field)
    {
        var body = SnsTestKit.Tamper(_kit.Notification("{\"eventType\":\"Delivery\"}", subject: "s"), field, "changed");

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_ATamperedConfirmationAddress_IsRejected()
    {
        var body = SnsTestKit.Tamper(_kit.SubscriptionConfirmation(), "SubscribeURL", "https://sns.us-east-1.amazonaws.com/?Action=ConfirmSubscription&Token=other");

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_SignedByAnotherKey_IsRejected()
    {
        using var other = new SnsTestKit();
        var body = other.Notification("{\"eventType\":\"Delivery\"}");

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_AForgedSignature_IsRejected()
    {
        var body = SnsTestKit.Tamper(_kit.Notification("m"), "Signature", Convert.ToBase64String(new byte[256]));

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_ASignatureThatIsNotBase64_IsRejected()
    {
        var body = SnsTestKit.Tamper(_kit.Notification("m"), "Signature", "!!!not base64!!!");

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_AnotherTopic_IsRejectedBeforeAnyCertificateIsFetched()
    {
        var provider = new FakeCertificateProvider(_kit.Certificate);
        var body = _kit.Notification("m", topic: "arn:aws:sns:us-east-1:123456789012:someone-elses-topic");

        var result = await Verifier(provider).Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
        Assert.Empty(provider.Requested);
    }

    [Theory]
    [InlineData("http://sns.us-east-1.amazonaws.com/SimpleNotificationService-test.pem")]
    [InlineData("https://evil.example.com/SimpleNotificationService-test.pem")]
    [InlineData("https://sns.us-east-1.amazonaws.com.evil.example.com/cert.pem")]
    public async Task Verify_ACertificateAddressThatIsNotHttpsOnAnSnsHost_IsRejectedWithoutFetching(string certUrl)
    {
        var provider = new FakeCertificateProvider(_kit.Certificate);
        var body = _kit.Notification("m", certUrl: certUrl);

        var result = await Verifier(provider).Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
        Assert.Empty(provider.Requested);
    }

    [Fact]
    public async Task Verify_WhenTheCertificateCannotBeFetched_IsRejected()
    {
        var body = _kit.Notification("m");

        var result = await Verifier(new FakeCertificateProvider(null)).Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_AnUnknownSignatureVersion_IsRejected()
    {
        var body = SnsTestKit.Tamper(_kit.Notification("m"), "SignatureVersion", "3");

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_AnUnknownType_IsRejected()
    {
        var body = SnsTestKit.Tamper(_kit.Notification("m"), "Type", "Surprise");

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"Type\":\"Notification\"}")]
    public async Task Verify_AnythingThatIsNotAnSnsMessage_IsRejectedAndNeverThrows(string? body)
    {
        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrEmpty(result.FailureReason));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Verify_NoConfiguredTopic_RefusesEverything(string? topic)
    {
        var result = await Verifier().Verify(_kit.Notification("m"), topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Verify_ABodyOverTheLimit_IsRejected()
    {
        var body = _kit.Notification(new string('x', SnsMessageVerifier.MaxBodyLength));

        var result = await Verifier().Verify(body, SnsTestKit.Topic);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void StringToSign_ANotification_ListsTheDocumentedFieldsInOrder()
    {
        var wire = new SnsWireMessage
        {
            Type = "Notification",
            MessageId = "id-1",
            TopicArn = "arn",
            Subject = "subj",
            Message = "msg",
            Timestamp = "ts",
        };

        Assert.Equal("Message\nmsg\nMessageId\nid-1\nSubject\nsubj\nTimestamp\nts\nTopicArn\narn\nType\nNotification\n", SnsMessageVerifier.StringToSign(wire));

        wire.Subject = null;
        Assert.Equal("Message\nmsg\nMessageId\nid-1\nTimestamp\nts\nTopicArn\narn\nType\nNotification\n", SnsMessageVerifier.StringToSign(wire));
    }

    [Fact]
    public void StringToSign_AConfirmation_ListsTheDocumentedFieldsInOrder()
    {
        var wire = new SnsWireMessage
        {
            Type = "SubscriptionConfirmation",
            MessageId = "id-1",
            TopicArn = "arn",
            Message = "msg",
            SubscribeUrl = "https://sns.us-east-1.amazonaws.com/x",
            Token = "tok",
            Timestamp = "ts",
        };

        Assert.Equal(
            "Message\nmsg\nMessageId\nid-1\nSubscribeURL\nhttps://sns.us-east-1.amazonaws.com/x\nTimestamp\nts\nToken\ntok\nTopicArn\narn\nType\nSubscriptionConfirmation\n",
            SnsMessageVerifier.StringToSign(wire));
    }
}
