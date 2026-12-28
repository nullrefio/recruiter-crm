using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

public class DeliveryStatusWebhookTests : InboundTestBase
{
    private readonly InboundWebhookService _sut;

    public DeliveryStatusWebhookTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = Webhooks;
    }

    private DbEntity.Message ArrangeSent(string sid = "SMout1", MessageStatusConstants status = MessageStatusConstants.Sent)
    {
        var texted = AddTexted(RecruiterA1.Id);
        var message = AddOutbound(texted.Point, "Twilio", sid, status: status);
        context.ChangeTracker.Clear();
        return message;
    }

    // ------------------------------------------------------------------------------- signature

    [Fact]
    public async Task ReceiveTwilioStatus_BadSignature_IsForbiddenAndChangesNothing()
    {
        // Arrange
        var message = ArrangeSent();
        var model = TwilioStatus("SMout1", "delivered");
        model.Signature = "AAAAAAAAAAAAAAAAAAAAAAAAAAA=";

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioStatus(model));

        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Sent, reloaded.Status);
        Assert.Null(reloaded.DeliveredTimestamp);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_SignedForTheReplyUrl_IsForbidden()
    {
        ArrangeSent();
        var model = Signed(InboundUrl, ("MessageSid", "SMout1"), ("MessageStatus", "delivered"));

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioStatus(model));
    }

    [Fact]
    public async Task ReceiveTwilioStatus_NoCallbackUrlConfigured_IsForbidden()
    {
        ArrangeSent();
        Settings.Twilio.StatusCallbackUrl = string.Empty;

        await Assert.ThrowsAsync<ForbiddenException>(() => Webhooks.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered")));
    }

    // ------------------------------------------------------------------------------- idempotence

    [Fact]
    public async Task ReceiveTwilioStatus_Delivered_MarksTheMessageDeliveredOnce()
    {
        // Arrange
        var message = ArrangeSent();

        // Act
        var result = await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Processed, result.Outcome);
        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Delivered, reloaded.Status);
        Assert.Equal(Now, reloaded.DeliveredTimestamp);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_ReplayedDeliveryUpdate_IsIdempotent()
    {
        // Arrange
        var message = ArrangeSent();
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered"));
        var firstDelivered = Now;
        Now = Noon.AddHours(2);

        // Act: the very same callback again, later
        var replay = await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered"));

        // Assert: nothing changed, including the timestamp
        Assert.Equal(WebhookOutcomeConstants.Duplicate, replay.Outcome);
        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Delivered, reloaded.Status);
        Assert.Equal(firstDelivered, reloaded.DeliveredTimestamp);
        Assert.Single(await Messages());
    }

    [Fact]
    public async Task ReceiveTwilioStatus_ALateSentAfterDelivered_NeverGoesBackwards()
    {
        // Arrange
        var message = ArrangeSent();
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered"));

        // Act: callbacks can arrive out of order
        var late = await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "sent"));
        var lateQueued = await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "queued"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Duplicate, late.Outcome);
        Assert.Equal(WebhookOutcomeConstants.Duplicate, lateQueued.Outcome);
        Assert.Equal(MessageStatusConstants.Delivered, (await Reload(message)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_AFailureAfterDelivery_DoesNotUndoTheDelivery()
    {
        // Arrange
        var message = ArrangeSent();
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered"));

        // Act
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "undelivered", "30003"));

        // Assert
        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Delivered, reloaded.Status);
        Assert.Null(reloaded.ErrorCode);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_Undelivered_RecordsTheFailureAndItsCode()
    {
        // Arrange
        var message = ArrangeSent();

        // Act
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "undelivered", "30003"));

        // Assert
        var reloaded = await Reload(message);
        Assert.Equal(MessageStatusConstants.Failed, reloaded.Status);
        Assert.Equal("Twilio30003", reloaded.ErrorCode);
        Assert.Null(reloaded.DeliveredTimestamp);

        // and a later "delivered" cannot revive it
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "delivered"));
        Assert.Equal(MessageStatusConstants.Failed, (await Reload(message)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_ForAMessageWeNeverSent_IsUnmatchedAndCreatesNothing()
    {
        // Arrange
        ArrangeSent();

        // Act
        var result = await _sut.ReceiveTwilioStatus(TwilioStatus("SMnobody", "delivered"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Unmatched, result.Outcome);
        Assert.Single(await Messages());
    }

    [Fact]
    public async Task ReceiveTwilioStatus_ForAnInboundMessage_ChangesNothing()
    {
        // Arrange: an inbound row that happens to carry the same provider id the callback names
        var texted = AddTexted(RecruiterA1.Id);
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Hello", "SMin1"));

        // Act
        var result = await _sut.ReceiveTwilioStatus(TwilioStatus("SMin1", "delivered"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Unmatched, result.Outcome);
        Assert.Equal(MessageStatusConstants.Received, (await Messages()).Single().Status);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_AStatusWeDoNotActOn_IsIgnored()
    {
        ArrangeSent();

        var result = await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "receiving"));

        Assert.Equal(WebhookOutcomeConstants.Ignored, result.Outcome);
    }

    // ------------------------------------------------------------------------------- provider says "opted out"

    [Fact]
    public async Task ReceiveTwilioStatus_Error21610_IsTreatedAsAStop()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        AddOutbound(texted.Point, "Twilio", "SMout1");
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "failed", "21610"));

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal("+14045550123", suppression.NormalizedValue);
        Assert.Equal(SuppressionReasonConstants.OptOut, suppression.Reason);
        Assert.Equal(EnrollmentStatusConstants.StoppedByOptOut, (await Reload(enrollment)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioStatus_Error21610Replayed_ChangesNothingTheSecondTime()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        AddOutbound(texted.Point, "Twilio", "SMout1");
        context.ChangeTracker.Clear();
        await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "failed", "21610"));

        // Act
        var replay = await _sut.ReceiveTwilioStatus(TwilioStatus("SMout1", "failed", "21610"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Duplicate, replay.Outcome);
        Assert.Single(await Suppressions());
    }
}
