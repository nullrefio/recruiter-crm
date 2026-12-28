using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;
using Nullref.RecruiterCrm.Integrations.Messaging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.SequenceDispatch.Services;

/// <summary>
/// The dispatcher end to end with the real gate, delivery service and sender selector, and fake senders. These are the cases
/// step 13 names for sending: no SMS without consent, a suppressed address never sent to, quiet hours in the recipient's
/// zone, the kill switches, and idempotent dispatch.
/// </summary>
public class SequenceDispatchServiceTests : MessagingTestBase
{
    private readonly SequenceDispatchService _sut;

    public SequenceDispatchServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = Dispatcher();
    }

    private int RealSends => SmsSender.Sent.Count + EmailSender.Sent.Count;

    // ------------------------------------------------------------------------------------------ kill switches

    [Fact]
    public async Task Dispatch_BothSwitchesOff_RecordsInTheOutboxAndSendsNothingThroughARealProvider()
    {
        // Arrange
        var sms = AddScenario(ChannelConstants.Sms);
        var email = AddScenario(ChannelConstants.Email);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(2, summary.Sent);
        Assert.Equal(0, RealSends);
        Assert.Equal(2, LogOnlySender.Sent.Count);

        var messages = await Messages();
        Assert.All(messages, m =>
        {
            Assert.Equal(MessageStatusConstants.Sent, m.Status);
            Assert.Equal("LogOnly", m.ProviderName);
            Assert.NotNull(m.SentTimestamp);
        });
        Assert.Equal(2, await context.Activity.CountAsync(x => x.Outcome == "Logged, not sent"));
    }

    [Fact]
    public async Task Dispatch_SmsSwitchOn_SendsTextsThroughTwilioButEmailStaysLogged()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var sms = AddScenario(ChannelConstants.Sms);
        var email = AddScenario(ChannelConstants.Email);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        var text = Assert.Single(SmsSender.Sent);
        Assert.Equal(ChannelConstants.Sms, text.Channel);
        Assert.Empty(EmailSender.Sent);
        var logged = Assert.Single(LogOnlySender.Sent);
        Assert.Equal(ChannelConstants.Email, logged.Channel);

        var providers = (await Messages()).ToDictionary(m => m.Channel, m => m.ProviderName);
        Assert.Equal("Twilio", providers[ChannelConstants.Sms]);
        Assert.Equal("LogOnly", providers[ChannelConstants.Email]);
    }

    [Fact]
    public async Task Dispatch_EmailSwitchOn_SendsEmailThroughTheProviderButTextsStayLogged()
    {
        // Arrange
        Settings.EmailEnabled = true;
        AddScenario(ChannelConstants.Sms);
        AddScenario(ChannelConstants.Email);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.Single(EmailSender.Sent);
        Assert.Empty(SmsSender.Sent);
        Assert.Single(LogOnlySender.Sent);
    }

    // ------------------------------------------------------------------------------------------ the gate

    [Fact]
    public async Task Dispatch_SmsWithoutConsent_IsNeverSentAndIsRecordedAsASkip()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms, consent: false);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Empty(LogOnlySender.Sent);
        Assert.Equal(1, summary.Skipped);

        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Blocked, message.Status);
        Assert.Equal(nameof(ContactDecisionReasonConstants.NoConsent), message.ErrorCode);
        Assert.Null(message.ProviderName);
        Assert.Equal(s.Point.Id, message.ContactPointId);

        var activity = await context.Activity.AsNoTracking().SingleAsync();
        Assert.Equal(message.Id, activity.MessageId);
        Assert.StartsWith("Blocked:", activity.Outcome);

        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Completed, enrollment.Status);
        Assert.Equal(1, enrollment.CurrentStepNumber);
    }

    [Fact]
    public async Task Dispatch_ConsentWithdrawn_IsNeverSent()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms, consent: false);
        AddConsent(s.Point, ChannelConstants.Sms, withdrawn: true);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Equal(nameof(ContactDecisionReasonConstants.ConsentWithdrawn), Assert.Single(await Messages()).ErrorCode);
    }

    [Theory]
    [InlineData(ChannelConstants.Sms)]
    [InlineData(ChannelConstants.Email)]
    public async Task Dispatch_SuppressedAddress_IsNeverSentEvenWhenConsentedAndEnrolled(ChannelConstants channel)
    {
        // Arrange
        Settings.SmsEnabled = true;
        Settings.EmailEnabled = true;
        var s = AddScenario(channel);
        AddSuppression(channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email, s.Point.Value);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Empty(LogOnlySender.Sent);
        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Blocked, message.Status);
        Assert.Equal(nameof(ContactDecisionReasonConstants.Suppressed), message.ErrorCode);
    }

    [Fact]
    public async Task Dispatch_PracticeLine_IsNeverTexted()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var prospect = AddProspect(RecruiterA1.Id);
        var point = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, kind: ContactPointKindConstants.Practice);
        AddConsent(point, ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, AddTemplate(ChannelConstants.Sms), 1);
        AddEnrollment(prospect.Id, sequence.Id, nextSendTimestamp: Now);
        context.ChangeTracker.Clear();

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Equal(nameof(ContactDecisionReasonConstants.PracticeLineNotTextable), Assert.Single(await Messages()).ErrorCode);
    }

    [Fact]
    public async Task Dispatch_DoNotContactProspect_EndsTheEnrolmentAfterOneBlockedRecord()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms, stage: ProspectStageConstants.DoNotContact);
        AddNextStep(s, ChannelConstants.Sms, 2, 24);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.StoppedByOptOut, enrollment.Status);
        Assert.Null(enrollment.NextSendTimestamp);
        Assert.NotNull(enrollment.StoppedReason);
        Assert.Single(await Messages());
        Assert.Equal(1, summary.Ended);
    }

    [Fact]
    public async Task Dispatch_TheGateIsAskedAgainAtSendTime_AndTheSecondAnswerWins()
    {
        // Arrange: the prospect is cleared at the first check, then a suppression "arrives" before the provider is called.
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        var gate = new FlippingContactGate(Gate, ContactDecisionReasonConstants.Suppressed);
        var sut = Dispatcher(gate);

        // Act
        var summary = await sut.DispatchDueSteps();

        // Assert
        Assert.Equal(2, gate.Calls);
        Assert.Equal(0, RealSends);
        Assert.Empty(LogOnlySender.Sent);
        Assert.Equal(1, summary.Skipped);
        Assert.Equal(0, summary.Sent);

        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Blocked, message.Status);
        Assert.Equal(nameof(ContactDecisionReasonConstants.Suppressed), message.ErrorCode);
        Assert.Equal(EnrollmentStatusConstants.Completed, (await ReloadEnrollment(s.Enrollment.Id)).Status);
    }

    [Fact]
    public async Task Dispatch_TheGateQuietHoursAnswerAtSendTime_DefersInsteadOfSkipping()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        var sut = Dispatcher(new FlippingContactGate(Gate, ContactDecisionReasonConstants.QuietHours));

        // Act
        var summary = await sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Equal(1, summary.Deferred);
        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Active, enrollment.Status);
        Assert.Equal(0, enrollment.CurrentStepNumber);
        Assert.True(enrollment.NextSendTimestamp > Now);
    }

    // ------------------------------------------------------------------------------------------ time

    [Fact]
    public async Task Dispatch_QuietHoursUseTheRecipientsZone_NotTheServersOrTheRecruiters()
    {
        // Arrange: the same instant is 10:00 in New York and 07:00 in Los Angeles.
        Settings.SmsEnabled = true;
        var east = AddScenario(ChannelConstants.Sms, timeZoneId: "America/New_York", startHour: 8, endHour: 20);
        var west = AddScenario(ChannelConstants.Sms, timeZoneId: "America/Los_Angeles", startHour: 8, endHour: 20);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, summary.Sent);
        Assert.Equal(1, summary.Deferred);

        var sent = Assert.Single(await Messages());
        Assert.Equal(east.Prospect.Id, sent.ProspectId);

        var held = await ReloadEnrollment(west.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Active, held.Status);
        Assert.Equal(0, held.CurrentStepNumber);
        Assert.True(held.NextSendTimestamp > Now);
    }

    [Fact]
    public async Task Dispatch_ADeferredEnrolment_IsSentOnceTheRecipientsMorningArrives()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var west = AddScenario(ChannelConstants.Sms, timeZoneId: "America/Los_Angeles", startHour: 9, endHour: 17);
        await _sut.DispatchDueSteps();
        var due = (await ReloadEnrollment(west.Enrollment.Id)).NextSendTimestamp!.Value;
        Assert.Empty(SmsSender.Sent);

        // Act: 09:00 in Los Angeles is 17:00 UTC.
        Now = due;
        await Dispatcher().DispatchDueSteps();

        // Assert
        Assert.Equal(new DateTime(2026, 1, 15, 17, 0, 0, DateTimeKind.Utc), due);
        Assert.Single(SmsSender.Sent);
    }

    [Fact]
    public async Task Dispatch_OutsideTheStepsSendWindow_WaitsForTheNextOpeningAndWritesNothing()
    {
        // Arrange: 19:00 in New York, window 09:00 to 17:00.
        Now = new DateTime(2026, 1, 16, 0, 0, 0, DateTimeKind.Utc);
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms, startHour: 9, endHour: 17);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, summary.Deferred);
        Assert.Empty(await Messages());
        Assert.Empty(await context.Activity.ToListAsync());
        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(new DateTime(2026, 1, 16, 14, 0, 0, DateTimeKind.Utc), enrollment.NextSendTimestamp);
    }

    [Fact]
    public async Task Dispatch_AStepThatIsNotDueYet_IsLeftAlone()
    {
        // Arrange
        var s = AddScenario(ChannelConstants.Sms);
        var tracked = await context.Enrollment.SingleAsync(x => x.Id == s.Enrollment.Id);
        tracked.NextSendTimestamp = Now.AddMinutes(1);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, summary.Examined);
        Assert.Empty(await Messages());
    }

    // ------------------------------------------------------------------------------------------ idempotence and progress

    [Fact]
    public async Task Dispatch_RunTwice_SendsOnce()
    {
        // Arrange
        Settings.SmsEnabled = true;
        AddScenario(ChannelConstants.Sms);

        // Act
        var first = await _sut.DispatchDueSteps();
        var second = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, first.Sent);
        Assert.Equal(0, second.Examined);
        Assert.Single(SmsSender.Sent);
        Assert.Single(await Messages());
        Assert.Single(await context.Activity.ToListAsync());
    }

    [Fact]
    public async Task Dispatch_TwoServiceInstancesOverTheSameData_SendOnce()
    {
        // Arrange
        Settings.SmsEnabled = true;
        AddScenario(ChannelConstants.Sms);

        // Act
        await Dispatcher().DispatchDueSteps();
        await Dispatcher().DispatchDueSteps();

        // Assert
        Assert.Single(SmsSender.Sent);
    }

    [Fact]
    public async Task Dispatch_MultiStep_AdvancesOneStepAtATimeAndSchedulesTheNextByItsDelay()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        AddNextStep(s, ChannelConstants.Sms, 2, delayHours: 48);

        // Act: step 1
        await _sut.DispatchDueSteps();

        // Assert: step 1 sent, step 2 waits 48 hours
        var afterFirst = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Active, afterFirst.Status);
        Assert.Equal(1, afterFirst.CurrentStepNumber);
        Assert.Equal(Now.AddHours(48), afterFirst.NextSendTimestamp);
        Assert.Single(SmsSender.Sent);

        // Act: nothing is due until the delay passes, then step 2 goes
        Assert.Equal(0, (await _sut.DispatchDueSteps()).Examined);
        Now = Now.AddHours(48);
        await Dispatcher().DispatchDueSteps();

        // Assert
        Assert.Equal(2, SmsSender.Sent.Count);
        var done = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Completed, done.Status);
        Assert.Equal(2, done.CurrentStepNumber);
        Assert.Null(done.NextSendTimestamp);
        Assert.NotNull(done.CompletedTimestamp);
        Assert.Equal(2, (await Messages()).Count);
    }

    [Fact]
    public async Task Dispatch_PausedAndEndedEnrolments_AreNotDispatched()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var paused = AddScenario(ChannelConstants.Sms);
        var tracked = await context.Enrollment.SingleAsync(x => x.Id == paused.Enrollment.Id);
        tracked.Status = EnrollmentStatusConstants.Paused;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, summary.Examined);
        Assert.Empty(SmsSender.Sent);
    }

    [Fact]
    public async Task Dispatch_ASwitchedOffSequenceOrTemplate_HoldsTheEnrolmentWithoutSending()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        var sequence = await context.Sequence.SingleAsync(x => x.Id == s.Sequence.Id);
        sequence.IsActive = false;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, summary.Deferred);
        Assert.Empty(SmsSender.Sent);
        Assert.Empty(await Messages());
        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Active, enrollment.Status);
        Assert.Equal(Now.AddMinutes(SequenceDispatchService.HoldMinutes), enrollment.NextSendTimestamp);
    }

    [Fact]
    public async Task Dispatch_AnEnrolmentWithNoStepsLeft_Completes()
    {
        // Arrange
        var s = AddScenario(ChannelConstants.Sms);
        var tracked = await context.Enrollment.SingleAsync(x => x.Id == s.Enrollment.Id);
        tracked.CurrentStepNumber = 5;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, summary.Ended);
        Assert.Equal(EnrollmentStatusConstants.Completed, (await ReloadEnrollment(s.Enrollment.Id)).Status);
        Assert.Empty(await Messages());
    }

    [Fact]
    public async Task Dispatch_RespectsTheBatchSize()
    {
        // Arrange
        Settings.SmsEnabled = true;
        Settings.DispatchBatchSize = 1;
        AddScenario(ChannelConstants.Sms);
        AddScenario(ChannelConstants.Sms);

        // Act
        var first = await _sut.DispatchDueSteps();
        var second = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, first.Examined);
        Assert.Equal(1, second.Examined);
        Assert.Equal(2, SmsSender.Sent.Count);
    }

    // ------------------------------------------------------------------------------------------ failures

    [Fact]
    public async Task Dispatch_ASendThatFails_IsRecordedDoesNotAdvanceAndDoesNotThrow()
    {
        // Arrange
        Settings.SmsEnabled = true;
        SmsSender.Fail = true;
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, summary.Failed);
        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Failed, message.Status);
        Assert.Equal("FakeFailure", message.ErrorCode);
        Assert.Equal("Twilio", message.ProviderName);
        Assert.Null(message.SentTimestamp);
        Assert.StartsWith("Failed:", (await context.Activity.SingleAsync()).Outcome);

        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Active, enrollment.Status);
        Assert.Equal(0, enrollment.CurrentStepNumber);
        Assert.Equal(Now.AddMinutes(SequenceDispatchService.RetryDelayMinutes), enrollment.NextSendTimestamp);
    }

    [Fact]
    public async Task Dispatch_AFailedStep_IsRetriedLaterAndSucceedsOnceTheProviderRecovers()
    {
        // Arrange
        Settings.SmsEnabled = true;
        SmsSender.Fail = true;
        var s = AddScenario(ChannelConstants.Sms);
        await _sut.DispatchDueSteps();

        // Act
        SmsSender.Fail = false;
        Now = Now.AddMinutes(SequenceDispatchService.RetryDelayMinutes);
        await Dispatcher().DispatchDueSteps();

        // Assert
        var messages = await Messages();
        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, m => m.Status == MessageStatusConstants.Failed);
        Assert.Contains(messages, m => m.Status == MessageStatusConstants.Sent);
        Assert.Equal(EnrollmentStatusConstants.Completed, (await ReloadEnrollment(s.Enrollment.Id)).Status);
    }

    [Fact]
    public async Task Dispatch_ThreeFailuresOfOneStep_PauseTheEnrolmentWithAReason()
    {
        // Arrange
        Settings.SmsEnabled = true;
        SmsSender.Fail = true;
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        DispatchSummary last = null!;
        for (var attempt = 1; attempt <= SequenceDispatchService.MaxAttempts; attempt++)
        {
            last = await Dispatcher().DispatchDueSteps();
            Now = Now.AddHours(24);
        }

        // Assert
        Assert.Equal(1, last.Paused);
        Assert.Equal(SequenceDispatchService.MaxAttempts, SmsSender.Sent.Count);
        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Paused, enrollment.Status);
        Assert.Equal(0, enrollment.CurrentStepNumber);
        Assert.Contains("failed 3 times", enrollment.StoppedReason);

        // And a paused enrolment is not picked up again.
        Assert.Equal(0, (await Dispatcher().DispatchDueSteps()).Examined);
    }

    [Fact]
    public async Task Dispatch_ASenderThatThrows_IsTreatedAsAFailedSend()
    {
        // Arrange
        Settings.SmsEnabled = true;
        SmsSender.Throw = new InvalidOperationException("provider exploded");
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, summary.Errors);
        Assert.Equal(1, summary.Failed);
        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Failed, message.Status);
        Assert.Equal("Exception", message.ErrorCode);
        Assert.DoesNotContain("exploded", message.ErrorMessage);
        Assert.Equal(0, (await ReloadEnrollment(s.Enrollment.Id)).CurrentStepNumber);
    }

    [Fact]
    public async Task Dispatch_OneBrokenEnrolment_DoesNotStopTheOthers()
    {
        // Arrange: an enrolment whose prospect is gone (the in-memory provider does not enforce the foreign key).
        Settings.SmsEnabled = true;
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, AddTemplate(ChannelConstants.Sms), 1);
        AddEnrollment(Guid.NewGuid(), sequence.Id, nextSendTimestamp: Now.AddMinutes(-30));
        var good = AddScenario(ChannelConstants.Sms);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(2, summary.Examined);
        Assert.Equal(1, summary.Errors);
        Assert.Equal(1, summary.Sent);
        Assert.Equal(EnrollmentStatusConstants.Completed, (await ReloadEnrollment(good.Enrollment.Id)).Status);
    }

    [Fact]
    public async Task Dispatch_ARowLeftQueuedByACrash_IsNeverSentAgainAndPausesTheEnrolment()
    {
        // Arrange: an earlier run queued the message, then died. Its lease on the enrolment has expired.
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        context.Message.Add(new DbEntity.Message
        {
            ProspectId = s.Prospect.Id,
            ContactPointId = s.Point.Id,
            EnrollmentId = s.Enrollment.Id,
            SequenceStepId = s.Step.Id,
            Channel = ChannelConstants.Sms,
            Direction = DirectionConstants.Outbound,
            Status = MessageStatusConstants.Queued,
            FromAddress = "+14045550100",
            ToAddress = s.Point.Value,
            Body = "Hello",
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(1, summary.Paused);
        Assert.Empty(SmsSender.Sent);
        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Failed, message.Status);
        Assert.Equal("Interrupted", message.ErrorCode);
        var enrollment = await ReloadEnrollment(s.Enrollment.Id);
        Assert.Equal(EnrollmentStatusConstants.Paused, enrollment.Status);
        Assert.Contains("may or may not", enrollment.StoppedReason);
    }

    [Fact]
    public async Task Dispatch_WhileASendIsInFlight_TheEnrolmentIsLeasedAndNotDue()
    {
        // Arrange: what another process would read while the provider call is still going.
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        DateTime? leaseSeenByTheSender = null;
        var probe = new ProbingSender(async () => leaseSeenByTheSender = (await ReloadEnrollment(s.Enrollment.Id)).NextSendTimestamp);
        var sut = GetService<SequenceDispatchService>(
            GetService<MessageDeliveryService>(Gate, new MessageSenderSelector(probe, probe, probe), Settings),
            Settings);

        // Act
        await sut.DispatchDueSteps();

        // Assert: the Queued save had already pushed the due time out by the lease.
        Assert.Equal(Now.AddMinutes(MessageDeliveryService.LeaseMinutes), leaseSeenByTheSender);
        var stored = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Sent, stored.Status);
    }

    private sealed class ProbingSender : IMessageSender
    {
        private readonly Func<Task> _whileSending;

        public ProbingSender(Func<Task> whileSending) => _whileSending = whileSending;

        public string Name => "Probe";

        public string FromAddress(ChannelConstants channel) => "probe";

        public async Task<SendResult> Send(OutboundMessage message)
        {
            await _whileSending();
            return SendResult.Success("probe-1");
        }
    }

    // ------------------------------------------------------------------------------------------ email rules

    [Fact]
    public async Task Dispatch_Email_CarriesTheUnsubscribeLinkAndPostalAddress()
    {
        // Arrange
        Settings.EmailEnabled = true;
        var s = AddScenario(ChannelConstants.Email);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        var sent = Assert.Single(EmailSender.Sent);
        Assert.Contains(Settings.PostalAddress, sent.Body);
        Assert.NotNull(sent.UnsubscribeUrl);
        Assert.StartsWith("https://crm.example.com/unsubscribe/", sent.UnsubscribeUrl);
        Assert.Contains(sent.UnsubscribeUrl, sent.Body);
        Assert.Equal(s.Point.Value, sent.To);

        var token = sent.UnsubscribeUrl!["https://crm.example.com/unsubscribe/".Length..];
        Assert.True(UnsubscribeToken.TryVerify(Settings.UnsubscribeSigningKey, token, out var contactPointId));
        Assert.Equal(s.Point.Id, contactPointId);

        var stored = Assert.Single(await Messages());
        Assert.Contains(Settings.PostalAddress, stored.Body);
        Assert.False(string.IsNullOrWhiteSpace(stored.Subject));
    }

    [Fact]
    public async Task Dispatch_LoggedEmail_ShowsTheSameFooterInTheOutbox()
    {
        // Arrange: both switches off.
        AddScenario(ChannelConstants.Email);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        var stored = Assert.Single(await Messages());
        Assert.Equal("LogOnly", stored.ProviderName);
        Assert.Contains(Settings.PostalAddress, stored.Body);
        Assert.Contains("/unsubscribe/", stored.Body);
    }

    [Fact]
    public async Task Dispatch_TheBrandsPostalAddress_WinsOverTheSettings()
    {
        // Arrange
        Settings.EmailEnabled = true;
        var brand = AddBrand();
        var tracked = await context.Brand.SingleAsync(x => x.Id == brand.Id);
        tracked.PostalAddress = "1 Brand Way, Nashville, TN 37201";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        AddScenario(ChannelConstants.Email, brand: brand);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        var sent = Assert.Single(EmailSender.Sent);
        Assert.Contains("1 Brand Way, Nashville, TN 37201", sent.Body);
        Assert.DoesNotContain(Settings.PostalAddress, sent.Body);
    }

    [Fact]
    public async Task Dispatch_EmailWithNoPostalAddress_IsNotSent()
    {
        // Arrange
        Settings.EmailEnabled = true;
        Settings.PostalAddress = string.Empty;
        var s = AddScenario(ChannelConstants.Email);

        // Act
        var summary = await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Empty(LogOnlySender.Sent);
        Assert.Equal(1, summary.Failed);
        var message = Assert.Single(await Messages());
        Assert.Equal(MessageStatusConstants.Failed, message.Status);
        Assert.Equal("NoPostalAddress", message.ErrorCode);
        Assert.Equal(0, (await ReloadEnrollment(s.Enrollment.Id)).CurrentStepNumber);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("https://crm.example.com", "too-short")]
    [InlineData("", "0123456789012345678901234567890123456789")]
    public async Task Dispatch_EmailWithoutAWorkingUnsubscribeSetup_IsNotSent(string baseUrl, string key)
    {
        // Arrange
        Settings.EmailEnabled = true;
        Settings.PublicBaseUrl = baseUrl;
        Settings.UnsubscribeSigningKey = key;
        AddScenario(ChannelConstants.Email);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.Equal(0, RealSends);
        Assert.Empty(LogOnlySender.Sent);
        Assert.Equal("NotConfigured", Assert.Single(await Messages()).ErrorCode);
    }

    [Fact]
    public async Task Dispatch_Sms_EndsWithTheOptOutLine()
    {
        // Arrange
        Settings.SmsEnabled = true;
        AddScenario(ChannelConstants.Sms);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.EndsWith("Reply STOP to opt out.", Assert.Single(SmsSender.Sent).Body);
    }

    [Fact]
    public async Task Dispatch_ATextTooLongOnceTheOptOutIsAdded_IsNotSent()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);
        var template = await context.MessageTemplate.SingleAsync(x => x.Id == s.Step.MessageTemplateId);
        template.Body = new string('x', 1600);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        Assert.Empty(SmsSender.Sent);
        Assert.Equal("BodyTooLong", Assert.Single(await Messages()).ErrorCode);
    }

    // ------------------------------------------------------------------------------------------ message content

    [Fact]
    public async Task Dispatch_MergeFieldsAreFilledFromTheProspect()
    {
        // Arrange
        Settings.SmsEnabled = true;
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        await _sut.DispatchDueSteps();

        // Assert: the default SMS template is "Hi {{first_name}}, {{recruiter_name}} here with new roles in {{state}}."
        var body = Assert.Single(SmsSender.Sent).Body;
        Assert.StartsWith("Hi Pat, Test", body);
        Assert.Contains("in GA.", body);
        Assert.DoesNotContain("{{", body);
    }

    [Fact]
    public async Task Dispatch_MessageRowLinksBackToTheEnrolmentAndStep()
    {
        // Arrange
        var s = AddScenario(ChannelConstants.Sms);

        // Act
        await _sut.DispatchDueSteps();

        // Assert
        var message = Assert.Single(await Messages());
        Assert.Equal(s.Enrollment.Id, message.EnrollmentId);
        Assert.Equal(s.Step.Id, message.SequenceStepId);
        Assert.Equal(s.Prospect.Id, message.ProspectId);
        Assert.Equal(DirectionConstants.Outbound, message.Direction);
        Assert.Equal(s.Point.Value, message.ToAddress);
        Assert.Equal(Now, message.SentTimestamp);
    }
}
