using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

public class SesWebhookTests : InboundTestBase
{
    private readonly InboundWebhookService _sut;

    public SesWebhookTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = Webhooks;
    }

    private void Accept(string eventJson) => SnsVerifier.Result = FakeSnsMessageVerifier.Notification(eventJson, Topic);

    // ------------------------------------------------------------------------------- verification

    [Fact]
    public async Task ReceiveSes_AMessageThatFailsVerification_IsForbiddenAndChangesNothing()
    {
        // Arrange: the fake refuses by default, as the real verifier does for a bad signature
        var texted = AddEmailed(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "SES", "ses-1", ChannelConstants.Email);
        context.ChangeTracker.Clear();

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveSes(Sns(SesEvent("Delivery", "ses-1"))));

        Assert.Equal(MessageStatusConstants.Sent, (await Reload(message)).Status);
    }

    [Fact]
    public async Task ReceiveSes_AsksTheVerifierAboutTheConfiguredTopic()
    {
        Accept(SesEvent("Open", "ses-1"));

        await _sut.ReceiveSes(Sns("{\"raw\":true}"));

        var call = Assert.Single(SnsVerifier.Calls);
        Assert.Equal("{\"raw\":true}", call.Body);
        Assert.Equal(Topic, call.ExpectedTopicArn);
    }

    [Fact]
    public async Task ReceiveSes_ASubscriptionConfirmation_IsConfirmedOnlyAfterVerification()
    {
        // Arrange
        SnsVerifier.Result = FakeSnsMessageVerifier.Confirmation(Topic);

        // Act
        var result = await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Confirmed, result.Outcome);
        var call = Assert.Single(SnsConfirmer.Calls);
        Assert.Equal("SubscriptionConfirmation", call.Type);
    }

    [Fact]
    public async Task ReceiveSes_AnUnverifiedSubscriptionConfirmation_IsNeverFollowed()
    {
        // Arrange: verification fails (the default for the fake)
        // Act
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveSes(Sns()));

        // Assert
        Assert.Empty(SnsConfirmer.Calls);
    }

    [Fact]
    public async Task ReceiveSes_AConfirmationThatCouldNotBeFollowed_IsIgnoredNotAnError()
    {
        SnsVerifier.Result = FakeSnsMessageVerifier.Confirmation(Topic);
        SnsConfirmer.Result = false;

        var result = await _sut.ReceiveSes(Sns());

        Assert.Equal(WebhookOutcomeConstants.Ignored, result.Outcome);
    }

    // ------------------------------------------------------------------------------- delivery events

    [Fact]
    public async Task ReceiveSes_Delivery_MarksTheEmailDelivered_AndAReplayChangesNothing()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "SES", "ses-1", ChannelConstants.Email);
        context.ChangeTracker.Clear();
        Accept(SesEvent("Delivery", "ses-1"));

        // Act
        var first = await _sut.ReceiveSes(Sns());
        var deliveredAt = Now;
        Now = Noon.AddHours(3);
        var replay = await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Processed, first.Outcome);
        Assert.Equal(WebhookOutcomeConstants.Duplicate, replay.Outcome);
        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Delivered, reloaded.Status);
        Assert.Equal(deliveredAt, reloaded.DeliveredTimestamp);
    }

    [Fact]
    public async Task ReceiveSes_ADeliveryForAnIdOfTheOtherProvider_DoesNotMatch()
    {
        // Arrange: a Twilio message whose sid happens to equal the SES message id
        var texted = AddTexted(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "Twilio", "shared-id");
        context.ChangeTracker.Clear();
        Accept(SesEvent("Delivery", "shared-id"));

        // Act
        var result = await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Unmatched, result.Outcome);
        Assert.Equal(MessageStatusConstants.Sent, (await Reload(message)).Status);
    }

    [Fact]
    public async Task ReceiveSes_APermanentBounce_FailsTheMessageSuppressesTheAddressAndDeactivatesThePoint()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "SES", "ses-1", ChannelConstants.Email);
        context.ChangeTracker.Clear();
        Accept(SesEvent("Bounce", "ses-1", ",\"bounce\":{\"bounceType\":\"Permanent\",\"bounceSubType\":\"General\"}"));

        // Act
        var result = await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Processed, result.Outcome);
        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Failed, reloaded.Status);
        Assert.Equal("Bounce:Permanent:General", reloaded.ErrorCode);
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(ContactPointTypeConstants.Email, suppression.Type);
        Assert.Equal("pat@example.com", suppression.NormalizedValue);
        Assert.Equal(SuppressionReasonConstants.Bounced, suppression.Reason);
        Assert.False((await Reload(texted.Point)).IsActive);

        // a replay is a no-op
        Assert.Equal(WebhookOutcomeConstants.Duplicate, (await _sut.ReceiveSes(Sns())).Outcome);
        Assert.Single(await Suppressions());
    }

    [Fact]
    public async Task ReceiveSes_ATransientBounce_FailsTheMessageButSuppressesNothing()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "SES", "ses-1", ChannelConstants.Email);
        context.ChangeTracker.Clear();
        Accept(SesEvent("Bounce", "ses-1", ",\"bounce\":{\"bounceType\":\"Transient\",\"bounceSubType\":\"MailboxFull\"}"));

        // Act
        await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(MessageStatusConstants.Failed, (await Reload(message)).Status);
        Assert.Empty(await Suppressions());
        Assert.True((await Reload(texted.Point)).IsActive);
    }

    [Fact]
    public async Task ReceiveSes_AComplaint_WithdrawsEmailConsentAndSuppressesTheAddress()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "SES", "ses-1", ChannelConstants.Email, MessageStatusConstants.Delivered);
        context.ChangeTracker.Clear();
        Accept(SesEvent("Complaint", "ses-1", ",\"complaint\":{}"));

        // Act
        await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(SuppressionReasonConstants.Complaint, suppression.Reason);
        Assert.Equal(MessageStatusConstants.Delivered, (await Reload(message)).Status);
    }

    [Fact]
    public async Task ReceiveSes_AnEventWeDoNotActOn_IsIgnored()
    {
        Accept(SesEvent("Open", "ses-1"));

        var result = await _sut.ReceiveSes(Sns());

        Assert.Equal(WebhookOutcomeConstants.Ignored, result.Outcome);
    }

    // ------------------------------------------------------------------------------- replies by email

    private static string Received(string messageId, string from, string text, string subject = "Re: New roles")
        => "{\"notificationType\":\"Received\",\"mail\":{\"messageId\":\"" + messageId + "\",\"source\":\"" + from + "\",\"destination\":[\"jobs@crm.example.com\"],"
           + "\"commonHeaders\":{\"from\":[\"" + from + "\"],\"subject\":\"" + subject + "\"}},"
           + "\"content\":\"Content-Type: text/plain\\r\\n\\r\\n" + text + "\\r\\n\"}";

    [Fact]
    public async Task ReceiveSes_AnEmailReply_StopsTheEnrollmentAndCreatesTheFollowUp()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id, channel: ChannelConstants.Email);
        context.ChangeTracker.Clear();
        Accept(Received("in-1", "pat@example.com", "Yes, please call me."));

        // Act
        var result = await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Processed, result.Outcome);
        Assert.Equal(EnrollmentStatusConstants.StoppedByReply, (await Reload(enrollment)).Status);
        var followUp = Assert.Single(await FollowUps());
        Assert.Equal(RecruiterA1.Id, followUp.AssignedUserId);
        Assert.Contains("Yes, please call me.", followUp.Notes);

        var message = Assert.Single(await Messages());
        Assert.Equal(ChannelConstants.Email, message.Channel);
        Assert.Equal(DirectionConstants.Inbound, message.Direction);
        Assert.Equal("SES", message.ProviderName);
        Assert.Equal("in-1", message.ProviderMessageId);
        Assert.Equal("Re: New roles", message.Subject);
        var activity = Assert.Single(await Activities());
        Assert.Equal(ActivityTypeConstants.Email, activity.Type);
        Assert.Equal(DirectionConstants.Inbound, activity.Direction);
    }

    [Fact]
    public async Task ReceiveSes_AnEmailReplayed_IsADuplicate()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        Accept(Received("in-1", "pat@example.com", "Yes"));
        await _sut.ReceiveSes(Sns());

        // Act
        var replay = await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Duplicate, replay.Outcome);
        Assert.Single(await Messages());
        Assert.Single(await FollowUps());
    }

    [Fact]
    public async Task ReceiveSes_AnEmailThatSaysUnsubscribe_WithdrawsEmailConsentAndSuppresses()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id, channel: ChannelConstants.Email);
        context.ChangeTracker.Clear();
        Accept(Received("in-1", "pat@example.com", "Unsubscribe"));

        // Act
        await _sut.ReceiveSes(Sns());

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(ContactPointTypeConstants.Email, suppression.Type);
        Assert.Equal(SuppressionReasonConstants.Unsubscribed, suppression.Reason);
        Assert.Equal(EnrollmentStatusConstants.StoppedByOptOut, (await Reload(enrollment)).Status);
        Assert.Empty(await FollowUps());
    }

    [Fact]
    public async Task ReceiveSes_AnEmailFromAnUnknownAddress_RecordsNothing()
    {
        Accept(Received("in-1", "stranger@example.net", "Who are you?"));

        var result = await _sut.ReceiveSes(Sns());

        Assert.Equal(WebhookOutcomeConstants.Unmatched, result.Outcome);
        Assert.Empty(await Messages());
        Assert.Empty(await FollowUps());
        Assert.Empty(await Suppressions());
    }
}
