using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

public class OptOutServiceTests : InboundTestBase
{
    public OptOutServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    private static OptOutRequest SmsStop(string value, bool stop = false, bool deactivate = false) => new()
    {
        Channel = ChannelConstants.Sms,
        Value = value,
        Reason = SuppressionReasonConstants.OptOut,
        Detail = "Replied STOP.",
        StopEnrollments = stop,
        DeactivateContactPoints = deactivate,
    };

    [Fact]
    public async Task OptOut_LeavesTheChangesUnsaved_UntilTheCallerSaves()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await OptOut.Apply(SmsStop("+14045550123"));

        // Assert
        Assert.True(result.Changed);
        Assert.Empty(await Suppressions());
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(texted.Consent)).Status);

        await context.SaveChangesAsync();
        Assert.Single(await Suppressions());
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
    }

    [Fact]
    public async Task OptOut_StopsEveryActiveAndPausedEnrolmentOfEveryProspectWithTheNumber()
    {
        // Arrange
        var first = AddTexted(RecruiterA1.Id);
        var second = AddTexted(RecruiterA2.Id);
        var active = AddEnrolment(first.Prospect.Id);
        var paused = AddEnrolment(second.Prospect.Id, EnrollmentStatusConstants.Paused);
        var done = AddEnrolment(second.Prospect.Id, EnrollmentStatusConstants.Completed);
        context.ChangeTracker.Clear();

        // Act
        var result = await OptOut.Apply(SmsStop("+14045550123", stop: true));
        await context.SaveChangesAsync();

        // Assert
        Assert.Equal(2, result.EnrollmentsStopped);
        foreach (var enrolment in new[] { active, paused })
        {
            var reloaded = await Reload(enrolment);
            Assert.Equal(EnrollmentStatusConstants.StoppedByOptOut, reloaded.Status);
            Assert.Null(reloaded.NextSendTimestamp);
            Assert.Equal(Noon, reloaded.CompletedTimestamp);
        }

        Assert.Equal(EnrollmentStatusConstants.Completed, (await Reload(done)).Status);
    }

    [Fact]
    public async Task OptOut_ANumberNobodyHas_StillSuppressesIt()
    {
        // Act
        var result = await OptOut.Apply(SmsStop("+14045559999"));
        await context.SaveChangesAsync();

        // Assert
        Assert.True(result.SuppressionAdded);
        Assert.Equal(0, result.ConsentsWithdrawn);
        Assert.Equal("+14045559999", Assert.Single(await Suppressions()).NormalizedValue);
    }

    [Fact]
    public async Task OptOut_Repeated_ReportsNothingChanged()
    {
        // Arrange
        AddTexted(RecruiterA1.Id);
        await OptOut.Apply(SmsStop("+14045550123", stop: true));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var again = await OptOut.Apply(SmsStop("+14045550123", stop: true));
        await context.SaveChangesAsync();

        // Assert
        Assert.False(again.Changed);
        Assert.Single(await Suppressions());
    }

    [Fact]
    public async Task OptOut_KeepsAnExistingSuppressionWhateverItsReason()
    {
        // Arrange
        AddSuppression(ContactPointTypeConstants.Phone, "+14045550123", SuppressionReasonConstants.Manual);
        context.ChangeTracker.Clear();

        // Act
        var result = await OptOut.Apply(SmsStop("+14045550123"));
        await context.SaveChangesAsync();

        // Assert
        Assert.False(result.SuppressionAdded);
        Assert.Equal(SuppressionReasonConstants.Manual, Assert.Single(await Suppressions()).Reason);
    }

    [Fact]
    public async Task OptOut_OnlyTouchesTheChannelAsked()
    {
        // Arrange: the same prospect consented to both email and texts
        var texted = AddTexted(RecruiterA1.Id);
        var email = AddContactPoint(texted.Prospect.Id, ContactPointTypeConstants.Email, "pat@example.com");
        var emailConsent = AddConsent(email, ChannelConstants.Email);
        context.ChangeTracker.Clear();

        // Act
        await OptOut.Apply(SmsStop("+14045550123"));
        await context.SaveChangesAsync();

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(emailConsent)).Status);
    }

    [Fact]
    public async Task OptOut_WithoutWithdrawConsent_LeavesConsentAlone_ButStillSuppresses()
    {
        // Arrange
        var texted = AddTexted(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        var request = new OptOutRequest
        {
            Channel = ChannelConstants.Sms,
            Value = "+14045550123",
            Reason = SuppressionReasonConstants.OptOut,
            WithdrawConsent = false,
        };

        // Act
        await OptOut.Apply(request);
        await context.SaveChangesAsync();

        // Assert
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(texted.Consent)).Status);
        Assert.Single(await Suppressions());
    }

    [Fact]
    public async Task OptOut_WithDeactivate_MarksTheContactPointInactive()
    {
        // Arrange
        var emailed = AddEmailed(RecruiterA1.Id, "gone@example.com");
        context.ChangeTracker.Clear();

        // Act
        var result = await OptOut.Apply(new OptOutRequest
        {
            Channel = ChannelConstants.Email,
            Value = "gone@example.com",
            Reason = SuppressionReasonConstants.Bounced,
            WithdrawConsent = false,
            DeactivateContactPoints = true,
        });
        await context.SaveChangesAsync();

        // Assert
        Assert.Equal(1, result.ContactPointsDeactivated);
        Assert.False((await Reload(emailed.Point)).IsActive);
    }
}
