using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Consent.Services;

public class ConsentServiceTests : TestBase
{
    private readonly ConsentService _sut;

    public ConsentServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<ConsentService>(access);
    }

    private static RecordConsentModel Grant(Guid contactPointId, ChannelConstants channel = ChannelConstants.Sms)
        => new()
        {
            ContactPointId = contactPointId,
            Channel = channel,
            Method = ConsentMethodConstants.Verbal,
            WordingShown = "May we text you about roles? Message and data rates may apply. Reply STOP to opt out.",
            EvidenceReference = "call-2026-03-10",
        };

    [Fact]
    public async Task Record_PersonalPhoneForSms_StoresGrantWithWordingAndTheRecruiter()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Record(prospect.Id, Grant(phone.Id));

        // Assert
        Assert.Equal(ConsentStatusConstants.Granted, result.Status);
        Assert.True(result.IsActive);
        Assert.Equal(ChannelConstants.Sms, result.Channel);
        Assert.Equal(RecruiterA1.Id, result.CapturedByUserId);
        Assert.Contains("Reply STOP", result.WordingShown);
        Assert.Equal("call-2026-03-10", result.EvidenceReference);
        var stored = await context.ConsentRecord.AsNoTracking().SingleAsync();
        Assert.Equal(Now, stored.ConsentTimestamp);
    }

    [Fact]
    public async Task Record_EmailAddressForEmail_IsAccepted()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Record(prospect.Id, Grant(email.Id, ChannelConstants.Email));

        // Assert
        Assert.Equal(ChannelConstants.Email, result.Channel);
    }

    [Fact]
    public async Task Record_SmsConsentOnAnEmailAddress_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(email.Id, ChannelConstants.Sms)));
        Assert.Empty(await context.ConsentRecord.ToListAsync());
    }

    [Fact]
    public async Task Record_EmailConsentOnAPhone_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(phone.Id, ChannelConstants.Email)));
    }

    [Fact]
    public async Task Record_SmsConsentOnAPracticeLine_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var line = AddContactPoint(prospect.Id, kind: ContactPointKindConstants.Practice);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(line.Id)));
        Assert.Empty(await context.ConsentRecord.ToListAsync());
    }

    [Fact]
    public async Task Record_SuppressedNumber_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddSuppression(ContactPointTypeConstants.Phone, phone.Value, SuppressionReasonConstants.OptOut);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(phone.Id)));
    }

    [Fact]
    public async Task Record_DoNotContactProspect_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.DoNotContact);
        var phone = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(phone.Id)));
    }

    [Fact]
    public async Task Record_InactiveContactPoint_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id, isActive: false);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(phone.Id)));
    }

    [Fact]
    public async Task Record_AlreadyGranted_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, Grant(phone.Id)));
        Assert.Equal(1, await context.ConsentRecord.CountAsync());
    }

    [Fact]
    public async Task Record_AfterAWithdrawal_AddsANewRowAndKeepsTheOldOne()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms, withdrawn: true);
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.Record(prospect.Id, Grant(phone.Id));

        // Assert
        var rows = await context.ConsentRecord.AsNoTracking().ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, x => x.Status == ConsentStatusConstants.Withdrawn);
        Assert.Single(rows, x => x.Status == ConsentStatusConstants.Granted);
    }

    [Fact]
    public async Task Record_MissingWording_ThrowsValidation()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);
        var model = Grant(phone.Id);
        model.WordingShown = "   ";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, model));
    }

    [Fact]
    public async Task Record_MethodUnknown_ThrowsValidation()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);
        var model = Grant(phone.Id);
        model.Method = ConsentMethodConstants.Unknown;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Record(prospect.Id, model));
    }

    [Fact]
    public async Task Record_ContactPointOfAnotherProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id);
        var other = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(other.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Record(mine.Id, Grant(phone.Id)));
    }

    [Fact]
    public async Task Record_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        var phone = AddContactPoint(theirs.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Record(theirs.Id, Grant(phone.Id)));
    }

    [Fact]
    public async Task Record_Viewer_ThrowsForbidden()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        var phone = AddContactPoint(prospect.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Record(prospect.Id, Grant(phone.Id)));
    }

    [Fact]
    public async Task Withdraw_ActiveGrant_StampsTheSameRowAndKeepsIt()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        var consent = AddConsent(phone, ChannelConstants.Sms);
        Now = Now.AddDays(3);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Withdraw(prospect.Id, consent.Id, new WithdrawConsentModel { Reason = "Asked on a call" });

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, result.Status);
        Assert.False(result.IsActive);
        Assert.Equal("Asked on a call", result.WithdrawnReason);
        var stored = await context.ConsentRecord.AsNoTracking().SingleAsync();
        Assert.Equal(consent.Id, stored.Id);
        Assert.Equal(Now, stored.WithdrawnTimestamp);
        Assert.Equal("I agree to be contacted.", stored.WordingShown);
    }

    [Fact]
    public async Task Withdraw_AlreadyWithdrawn_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        var consent = AddConsent(phone, ChannelConstants.Sms, withdrawn: true);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Withdraw(prospect.Id, consent.Id, new WithdrawConsentModel()));
    }

    [Fact]
    public async Task Withdraw_ProspectInDoNotContactStage_IsStillAllowed()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.DoNotContact);
        var phone = AddContactPoint(prospect.Id);
        var consent = AddConsent(phone, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Withdraw(prospect.Id, consent.Id, new WithdrawConsentModel());

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, result.Status);
    }

    [Fact]
    public async Task Withdraw_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        var phone = AddContactPoint(theirs.Id);
        var consent = AddConsent(phone, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Withdraw(theirs.Id, consent.Id, new WithdrawConsentModel()));
    }

    [Fact]
    public async Task Get_ListsNewestFirstIncludingWithdrawn()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        var older = AddConsent(phone, ChannelConstants.Sms, withdrawn: true);
        Now = Now.AddDays(1);
        var newer = AddConsent(phone, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(prospect.Id);

        // Assert
        Assert.Equal(new[] { newer.Id, older.Id }, result.Items.Select(x => x.ConsentId));
        Assert.True(result.Items.First().IsActive);
        Assert.False(result.Items.Last().IsActive);
    }

    [Fact]
    public async Task Get_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(theirs.Id));
    }
}
