using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class SnsSubscriptionConfirmerTests
{
    private readonly StubHttpHandler _handler = new();

    private SnsSubscriptionConfirmer Confirmer() => new(NullLoggerFactory.Instance, new StubHttpClientFactory(_handler));

    private static SnsVerification Confirmation(string url, bool valid = true, string type = "SubscriptionConfirmation")
        => new() { IsValid = valid, Type = type, SubscribeUrl = url, TopicArn = SnsTestKit.Topic, MessageId = "m" };

    [Fact]
    public async Task Confirm_AVerifiedConfirmation_CallsTheAddressAndReportsSuccess()
    {
        var url = "https://sns.us-east-1.amazonaws.com/?Action=ConfirmSubscription&Token=t";

        var confirmed = await Confirmer().Confirm(Confirmation(url));

        Assert.True(confirmed);
        var seen = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Get, seen.Request.Method);
        Assert.Equal(url, seen.Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Confirm_NotVerified_NeverCallsAnything()
    {
        var confirmed = await Confirmer().Confirm(Confirmation("https://sns.us-east-1.amazonaws.com/?Token=t", valid: false));

        Assert.False(confirmed);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Confirm_ANotificationIsNotAConfirmation()
    {
        var confirmed = await Confirmer().Confirm(Confirmation("https://sns.us-east-1.amazonaws.com/?Token=t", type: "Notification"));

        Assert.False(confirmed);
        Assert.Empty(_handler.Requests);
    }

    [Theory]
    [InlineData("https://evil.example.com/?Token=t")]
    [InlineData("http://sns.us-east-1.amazonaws.com/?Token=t")]
    [InlineData("")]
    public async Task Confirm_AnAddressThatIsNotAnSnsHost_NeverCallsAnything(string url)
    {
        var confirmed = await Confirmer().Confirm(Confirmation(url));

        Assert.False(confirmed);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Confirm_AFailureAnswer_IsFalse()
    {
        _handler.Status = System.Net.HttpStatusCode.Forbidden;

        Assert.False(await Confirmer().Confirm(Confirmation("https://sns.us-east-1.amazonaws.com/?Token=t")));
    }

    [Fact]
    public async Task Confirm_ANetworkFailure_IsFalseAndDoesNotThrow()
    {
        _handler.Throw = new HttpRequestException("boom");

        Assert.False(await Confirmer().Confirm(Confirmation("https://sns.us-east-1.amazonaws.com/?Token=t")));
    }
}
