using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Message.Services;

/// <summary>
/// The delivery pipeline on its own, without the dispatcher: what <c>Deliver</c> returns and what it leaves unsaved. The
/// gate, kill-switch and timing cases are covered end to end in <c>SequenceDispatchServiceTests</c>.
/// </summary>
public class MessageDeliveryServiceTests : MessagingTestBase
{
    public MessageDeliveryServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    private static DeliveryRequest RequestFor(Scenario s, string body = "Hi {{first_name}}")
        => new()
        {
            ProspectId = s.Prospect.Id,
            Channel = s.Step.Channel,
            SubjectTemplate = "Hello {{first_name}}",
            BodyTemplate = body,
            EnrollmentId = s.Enrollment.Id,
            SequenceStepId = s.Step.Id,
            WindowStartHour = s.Step.SendWindowStartHour,
            WindowEndHour = s.Step.SendWindowEndHour,
        };

    [Fact]
    public async Task Deliver_Allowed_SendsAndLeavesTheFinalStateAndItsActivityUnsaved()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        var result = await Delivery().Deliver(RequestFor(s));

        // Assert: the Queued row was saved before the call; the Sent state and the activity are still pending.
        Assert.Equal(DeliveryOutcome.Sent, result.Outcome);
        Assert.Equal(MessageStatusConstants.Sent, result.Message!.Status);
        var stored = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Queued, stored.Status);
        Assert.Empty(await context.Activity.AsNoTracking().ToListAsync());

        await context.SaveChangesAsync();
        Assert.Equal(MessageStatusConstants.Sent, Assert.Single(await Messages()).Status);
        Assert.Single(await context.Activity.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Deliver_Refused_WritesNoQueuedRowAndNoCallToAnySender()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms, consent: false);

        // Act
        var result = await Delivery().Deliver(RequestFor(s));

        // Assert: nothing is saved by Deliver itself for a refusal; the Blocked row is pending for the caller's save.
        Assert.Equal(DeliveryOutcome.Blocked, result.Outcome);
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, result.Reason);
        Assert.Empty(await Messages());
        Assert.Equal(0, SmsSender.Sent.Count + LogOnlySender.Sent.Count + EmailSender.Sent.Count);
        Assert.Equal(MessageStatusConstants.Blocked, result.Message!.Status);
    }

    [Fact]
    public async Task Deliver_ForAProspectThatDoesNotExist_IsNotFound()
    {
        // Arrange
        var request = new DeliveryRequest { ProspectId = Guid.NewGuid(), Channel = ChannelConstants.Sms, BodyTemplate = "Hi" };

        // Act and Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Delivery().Deliver(request));
        Assert.Empty(await Messages());
    }

    [Fact]
    public async Task Deliver_AChannelTheGateDoesNotCover_IsBlocked()
    {
        // Arrange
        var s = AddScenario(ChannelConstants.Sms);
        var request = new DeliveryRequest { ProspectId = s.Prospect.Id, Channel = ChannelConstants.Unknown, BodyTemplate = "Hi" };

        // Act
        var result = await Delivery().Deliver(request);

        // Assert
        Assert.Equal(DeliveryOutcome.Blocked, result.Outcome);
        Assert.Equal(ContactDecisionReasonConstants.UnsupportedChannel, result.Reason);
        Assert.Equal(0, SmsSender.Sent.Count + LogOnlySender.Sent.Count + EmailSender.Sent.Count);
    }

    [Fact]
    public async Task Deliver_UsesTheSenderThatTheSwitchChoosesForTheFromAddress()
    {
        // Arrange: switch off, so the log-only sender's "from" is what the row shows.
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        var result = await Delivery().Deliver(RequestFor(s));

        // Assert
        Assert.Equal("log-only", result.Message!.FromAddress);
        Assert.Equal("LogOnly", result.Message.ProviderName);
    }
}
