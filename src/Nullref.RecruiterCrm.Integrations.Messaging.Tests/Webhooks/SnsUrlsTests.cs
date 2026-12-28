using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class SnsUrlsTests
{
    [Theory]
    [InlineData("https://sns.us-east-1.amazonaws.com/SimpleNotificationService-abc123.pem")]
    [InlineData("https://sns.eu-west-2.amazonaws.com/SimpleNotificationService-abc123.pem")]
    [InlineData("https://SNS.US-EAST-1.AMAZONAWS.COM/cert.PEM")]
    [InlineData("https://sns.cn-north-1.amazonaws.com.cn/SimpleNotificationService-abc123.pem")]
    public void IsTrustedCertificateUrl_HttpsOnAnSnsHostEndingInPem_IsTrusted(string url)
    {
        Assert.True(SnsUrls.IsTrustedCertificateUrl(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("http://sns.us-east-1.amazonaws.com/cert.pem")]
    [InlineData("https://evil.example.com/cert.pem")]
    [InlineData("https://sns.us-east-1.amazonaws.com.evil.example.com/cert.pem")]
    [InlineData("https://evil.example.com/sns.us-east-1.amazonaws.com/cert.pem")]
    [InlineData("https://amazonaws.com/cert.pem")]
    [InlineData("https://mybucket.s3.amazonaws.com/cert.pem")]
    [InlineData("https://sns.us-east-1.amazonaws.com:8443/cert.pem")]
    [InlineData("https://user:pass@sns.us-east-1.amazonaws.com/cert.pem")]
    [InlineData("https://sns.us-east-1.amazonaws.com/cert.pem#frag")]
    [InlineData("https://sns.us-east-1.amazonaws.com/cert.txt")]
    [InlineData("https://sns.us-east-1.amazonaws.com/")]
    [InlineData("ftp://sns.us-east-1.amazonaws.com/cert.pem")]
    [InlineData("https://sns..amazonaws.com/cert.pem")]
    public void IsTrustedCertificateUrl_Anything_Else_IsNotTrusted(string? url)
    {
        Assert.False(SnsUrls.IsTrustedCertificateUrl(url));
    }

    [Fact]
    public void IsTrustedSubscribeUrl_NeedsNoPemExtension_ButTheSameHostRules()
    {
        Assert.True(SnsUrls.IsTrustedSubscribeUrl("https://sns.us-east-1.amazonaws.com/?Action=ConfirmSubscription&TopicArn=x&Token=y"));
        Assert.False(SnsUrls.IsTrustedSubscribeUrl("http://sns.us-east-1.amazonaws.com/?Action=ConfirmSubscription"));
        Assert.False(SnsUrls.IsTrustedSubscribeUrl("https://evil.example.com/?Action=ConfirmSubscription"));
        Assert.False(SnsUrls.IsTrustedSubscribeUrl(null));
    }

    [Fact]
    public void IsTrustedCertificateUrl_AnAbsurdlyLongUrl_IsNotTrusted()
    {
        Assert.False(SnsUrls.IsTrustedCertificateUrl("https://sns.us-east-1.amazonaws.com/" + new string('a', 3000) + ".pem"));
    }
}
