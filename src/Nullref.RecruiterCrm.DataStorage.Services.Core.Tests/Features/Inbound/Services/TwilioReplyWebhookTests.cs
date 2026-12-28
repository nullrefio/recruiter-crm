using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

public class TwilioReplyWebhookTests : InboundTestBase
{
    private readonly InboundWebhookService _sut;

    public TwilioReplyWebhookTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = Webhooks;
    }

    // ------------------------------------------------------------------------------- signature

    [Fact]
    public async Task ReceiveTwilioReply_BadSignature_IsForbiddenAndWritesNothing()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        var model = Text("+14045550123", "Yes, tell me more", "SMin1");
        model.Signature = "AAAAAAAAAAAAAAAAAAAAAAAAAAA=";
        context.ChangeTracker.Clear();

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioReply(model));

        Assert.Empty(await Messages());
        Assert.Empty(await Activities());
        Assert.Empty(await FollowUps());
        Assert.Equal(EnrollmentStatusConstants.Active, (await Reload(enrollment)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioReply_MissingSignature_IsForbidden()
    {
        var model = Text("+14045550123", "Hello", "SMin1");
        model.Signature = string.Empty;

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioReply(model));
    }

    [Fact]
    public async Task ReceiveTwilioReply_ATamperedBody_IsForbidden()
    {
        var model = Text("+14045550123", "Hello", "SMin1");
        model.Form["Body"] = ["STOP"];

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioReply(model));
    }

    [Fact]
    public async Task ReceiveTwilioReply_SignedForTheStatusUrl_IsForbidden()
    {
        var model = Signed(StatusUrl, ("MessageSid", "SMin1"), ("From", "+14045550123"), ("Body", "Hello"));

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioReply(model));
    }

    [Fact]
    public async Task ReceiveTwilioReply_SignedWithAnotherToken_IsForbidden()
    {
        var model = new TwilioWebhookModel { Form = new Dictionary<string, string[]> { ["MessageSid"] = ["SM1"], ["From"] = ["+14045550123"], ["Body"] = ["Hi"] } };
        model.Signature = TwilioSignatureVerifier.Compute("another-token", InboundUrl, model.Form.SelectMany(p => p.Value.Select(v => new KeyValuePair<string, string>(p.Key, v))));

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ReceiveTwilioReply(model));
    }

    [Theory]
    [InlineData("token")]
    [InlineData("url")]
    public async Task ReceiveTwilioReply_NotConfigured_IsForbiddenEvenWithAValidLookingSignature(string missing)
    {
        // Arrange: a signature that would verify if the setting were present.
        var model = Text("+14045550123", "Hello", "SMin1");
        if (missing == "token") Settings.Twilio.AuthToken = string.Empty;
        else Settings.Twilio.InboundUrl = string.Empty;
        var sut = Webhooks;

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => sut.ReceiveTwilioReply(model));
        Assert.Empty(await Messages());
    }

    // ------------------------------------------------------------------------------- an ordinary reply

    [Fact]
    public async Task ReceiveTwilioReply_FromAKnownProspect_StopsTheEnrollmentAndCreatesTheFollowUp()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.ReceiveTwilioReply(Text("(404) 555-0123", "Yes, tell me more", "SMin1"));

        // Assert: the enrolment
        Assert.Equal(WebhookOutcomeConstants.Processed, result.Outcome);
        var stopped = await Reload(enrollment);
        Assert.Equal(EnrollmentStatusConstants.StoppedByReply, stopped.Status);
        Assert.Null(stopped.NextSendTimestamp);
        Assert.Equal(Now, stopped.CompletedTimestamp);

        // Assert: the follow-up goes to the prospect's owner and is open
        var followUp = Assert.Single(await FollowUps());
        Assert.Equal(texted.Prospect.Id, followUp.ProspectId);
        Assert.Equal(RecruiterA1.Id, followUp.AssignedUserId);
        Assert.False(followUp.IsDone);
        Assert.Contains("Yes, tell me more", followUp.Notes);
        Assert.Equal(Now, followUp.DueTimestamp);

        // Assert: the inbound message and its activity
        var message = Assert.Single(await Messages());
        Assert.Equal(DirectionConstants.Inbound, message.Direction);
        Assert.Equal(MessageStatusConstants.Received, message.Status);
        Assert.Equal(ChannelConstants.Sms, message.Channel);
        Assert.Equal(texted.Prospect.Id, message.ProspectId);
        Assert.Equal(texted.Point.Id, message.ContactPointId);
        Assert.Equal("+14045550123", message.FromAddress);
        Assert.Equal("Yes, tell me more", message.Body);
        Assert.Equal("Twilio", message.ProviderName);
        Assert.Equal("SMin1", message.ProviderMessageId);
        Assert.Equal(Now, message.ReceivedTimestamp);

        var activity = Assert.Single(await Activities());
        Assert.Equal(ActivityTypeConstants.Text, activity.Type);
        Assert.Equal(DirectionConstants.Inbound, activity.Direction);
        Assert.Equal(message.Id, activity.MessageId);
        Assert.Null(activity.LoggedByUserId);

        // Assert: a reply is not an opt-out
        Assert.Empty(await Suppressions());
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(texted.Consent)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioReply_StopsAPausedEnrollmentToo_ButNotAFinishedOne()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var active = AddEnrolment(texted.Prospect.Id);
        var paused = AddEnrolment(texted.Prospect.Id, EnrollmentStatusConstants.Paused);
        var completed = AddEnrolment(texted.Prospect.Id, EnrollmentStatusConstants.Completed);
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Call me", "SMin1"));

        // Assert
        Assert.Equal(EnrollmentStatusConstants.StoppedByReply, (await Reload(active)).Status);
        Assert.Equal(EnrollmentStatusConstants.StoppedByReply, (await Reload(paused)).Status);
        Assert.Equal(EnrollmentStatusConstants.Completed, (await Reload(completed)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioReply_Replayed_IsADuplicateAndChangesNothing()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        AddEnrolment(texted.Prospect.Id);
        context.ChangeTracker.Clear();
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Yes", "SMin1"));
        Now = Noon.AddMinutes(5);

        // Act
        var replay = await _sut.ReceiveTwilioReply(Text("+14045550123", "Yes", "SMin1"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Duplicate, replay.Outcome);
        Assert.Single(await Messages());
        Assert.Single(await Activities());
        Assert.Single(await FollowUps());
    }

    [Fact]
    public async Task ReceiveTwilioReply_ASecondReplyWhileTheFollowUpIsOpen_IsRecordedWithoutAnotherFollowUp()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Yes", "SMin1"));

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Also, what about Georgia?", "SMin2"));

        // Assert
        Assert.Equal(2, (await Messages()).Count);
        Assert.Single(await FollowUps());
    }

    [Fact]
    public async Task ReceiveTwilioReply_ADoNotContactProspect_IsRecordedButGetsNoFollowUp()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id, stage: ProspectStageConstants.DoNotContact);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Why are you texting me?", "SMin1"));

        // Assert
        Assert.Single(await Messages());
        Assert.Empty(await FollowUps());
        Assert.Equal(EnrollmentStatusConstants.StoppedByReply, (await Reload(enrollment)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioReply_ANumberSharedByTwoProspects_BelongsToTheOneWeTextedLast()
    {
        // Arrange: the same number on two prospects; we wrote to the second one most recently.
        var first = AddTexted(RecruiterA1.Id, "+14045550123");
        var second = AddTexted(RecruiterA2.Id, "+14045550123");
        AddOutbound(first.Point, "Twilio", "SMout1", sentTimestamp: Now.AddDays(-3));
        AddOutbound(second.Point, "Twilio", "SMout2", sentTimestamp: Now.AddDays(-1));
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Yes", "SMin1"));

        // Assert
        var inbound = (await Messages()).Single(x => x.Direction == DirectionConstants.Inbound);
        Assert.Equal(second.Prospect.Id, inbound.ProspectId);
        var followUp = Assert.Single(await FollowUps());
        Assert.Equal(RecruiterA2.Id, followUp.AssignedUserId);
    }

    [Fact]
    public async Task ReceiveTwilioReply_LinksTheInboundMessageToTheEnrollmentThatLastWroteToThem()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        AddOutbound(texted.Point, "Twilio", "SMout1", enrollmentId: enrollment.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "Yes", "SMin1"));

        // Assert
        var inbound = (await Messages()).Single(x => x.Direction == DirectionConstants.Inbound);
        Assert.Equal(enrollment.Id, inbound.EnrollmentId);
    }

    // ------------------------------------------------------------------------------- unknown senders

    [Fact]
    public async Task ReceiveTwilioReply_FromAnUnknownNumber_CreatesNoProspectNoMessageAndNoFollowUp()
    {
        // Arrange
        var prospectsBefore = await context.Prospect.AsNoTracking().CountAsync();

        // Act
        var result = await _sut.ReceiveTwilioReply(Text("+14045559999", "Who is this?", "SMin1"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Unmatched, result.Outcome);
        Assert.Equal(prospectsBefore, await context.Prospect.AsNoTracking().CountAsync());
        Assert.Empty(await Messages());
        Assert.Empty(await Activities());
        Assert.Empty(await FollowUps());
        Assert.Empty(await Suppressions());
    }

    [Fact]
    public async Task ReceiveTwilioReply_StopFromAnUnknownNumber_StillSuppressesTheNumber()
    {
        // Act
        var result = await _sut.ReceiveTwilioReply(Text("+14045559999", "STOP", "SMin1"));

        // Assert
        Assert.Equal(WebhookOutcomeConstants.Unmatched, result.Outcome);
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(ContactPointTypeConstants.Phone, suppression.Type);
        Assert.Equal("+14045559999", suppression.NormalizedValue);
        Assert.Equal(SuppressionReasonConstants.OptOut, suppression.Reason);
        Assert.Null(suppression.ProspectId);
        Assert.Empty(await Messages());
        Assert.Empty(await FollowUps());
    }

    [Fact]
    public async Task ReceiveTwilioReply_FromASenderThatIsNotAPhoneNumber_IsIgnored()
    {
        var result = await _sut.ReceiveTwilioReply(Text("whatsapp:+14045550123", "hi", "SMin1"));

        Assert.Equal(WebhookOutcomeConstants.Ignored, result.Outcome);
        Assert.Empty(await Messages());
    }

    // ------------------------------------------------------------------------------- STOP

    [Theory]
    [InlineData("STOP")]
    [InlineData("stop")]
    [InlineData("  Unsubscribe ")]
    [InlineData("CANCEL")]
    [InlineData("End")]
    [InlineData("quit")]
    public async Task ReceiveTwilioReply_StopKeyword_WithdrawsConsentSuppressesAndStopsEveryEnrollmentForThatNumber(string keyword)
    {
        // Arrange: two prospects share the number, one has two enrolments; a third prospect has another number.
        var a = AddTexted(RecruiterA1.Id, "+14045550123");
        var b = AddTexted(RecruiterA2.Id, "+14045550123");
        var other = AddTexted(RecruiterA1.Id, "+14045550188");
        var a1 = AddEnrolment(a.Prospect.Id);
        var a2 = AddEnrolment(a.Prospect.Id, EnrollmentStatusConstants.Paused);
        var b1 = AddEnrolment(b.Prospect.Id);
        var otherEnrollment = AddEnrolment(other.Prospect.Id);
        var emailConsent = AddConsent(AddContactPoint(a.Prospect.Id, ContactPointTypeConstants.Email, "pat@example.com"), ChannelConstants.Email);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.ReceiveTwilioReply(Text("+14045550123", keyword, "SMin1"));

        // Assert: consent withdrawn on both prospects' contact points, with the evidence kept
        Assert.Equal(WebhookOutcomeConstants.Processed, result.Outcome);
        foreach (var consent in new[] { a.Consent, b.Consent })
        {
            var reloaded = await Reload(consent);
            Assert.Equal(ConsentStatusConstants.Withdrawn, reloaded.Status);
            Assert.Equal(Now, reloaded.WithdrawnTimestamp);
            Assert.False(string.IsNullOrWhiteSpace(reloaded.WithdrawnReason));
        }

        // Assert: one suppression for the number, in the same save
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(ContactPointTypeConstants.Phone, suppression.Type);
        Assert.Equal("+14045550123", suppression.NormalizedValue);
        Assert.Equal(SuppressionReasonConstants.OptOut, suppression.Reason);
        Assert.Null(suppression.AddedByUserId);

        // Assert: every enrolment for that number is stopped by opt-out
        foreach (var enrollment in new[] { a1, a2, b1 })
        {
            var stopped = await Reload(enrollment);
            Assert.Equal(EnrollmentStatusConstants.StoppedByOptOut, stopped.Status);
            Assert.Null(stopped.NextSendTimestamp);
            Assert.Equal(Now, stopped.CompletedTimestamp);
        }

        // Assert: nothing else was touched
        Assert.Equal(EnrollmentStatusConstants.Active, (await Reload(otherEnrollment)).Status);
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(other.Consent)).Status);
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(emailConsent)).Status);

        // Assert: the STOP itself is on the timeline, and it is no reason for a follow-up
        Assert.Single(await Messages());
        Assert.Single(await Activities());
        Assert.Empty(await FollowUps());
    }

    [Fact]
    public async Task ReceiveTwilioReply_StopThenGate_TheNumberCanNoLongerBeContacted()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var gate = GetService<ContactGateService>();
        context.ChangeTracker.Clear();
        Assert.True((await gate.CanContact(texted.Prospect.Id, ChannelConstants.Sms)).Allowed);

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "STOP", "SMin1"));

        // Assert
        var decision = await gate.CanContact(texted.Prospect.Id, ChannelConstants.Sms);
        Assert.False(decision.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.Suppressed, decision.Reason);
    }

    [Fact]
    public async Task ReceiveTwilioReply_AStopKeywordSentAgain_AddsNoSecondSuppression()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        await _sut.ReceiveTwilioReply(Text("+14045550123", "STOP", "SMin1"));

        // Act: a different message id, so it is not a replay
        await _sut.ReceiveTwilioReply(Text("+14045550123", "STOP", "SMin2"));

        // Assert
        Assert.Single(await Suppressions());
        Assert.Equal(2, (await Messages()).Count);
    }

    [Fact]
    public async Task ReceiveTwilioReply_StopAlreadyOnTheSuppressionList_KeepsTheEarlierEntry()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        AddSuppression(ContactPointTypeConstants.Phone, "+14045550123", SuppressionReasonConstants.Manual);
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "STOP", "SMin1"));

        // Assert
        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(SuppressionReasonConstants.Manual, suppression.Reason);
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
    }

    [Fact]
    public async Task ReceiveTwilioReply_ASentenceThatContainsStop_IsAnOrdinaryReply()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.ReceiveTwilioReply(Text("+14045550123", "please stop calling my office, text me instead", "SMin1"));

        // Assert: not an opt-out, so the recruiter hears about it
        Assert.Empty(await Suppressions());
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(texted.Consent)).Status);
        Assert.Equal(EnrollmentStatusConstants.StoppedByReply, (await Reload(enrollment)).Status);
        Assert.Single(await FollowUps());
    }
}
