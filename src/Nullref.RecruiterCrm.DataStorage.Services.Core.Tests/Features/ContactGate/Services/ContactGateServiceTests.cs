using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.ContactGate.Services;

public class ContactGateServiceTests : TestBase
{
    private readonly ContactGateService _sut;

    public ContactGateServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        // 17:00 UTC on 10 March 2026 (daylight saving time has started in the US): 13:00 in New York, 10:00 in Los Angeles.
        Now = new DateTime(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);
        _sut = GetService<ContactGateService>();
    }

    /// <summary>A prospect with one personal phone that has granted SMS consent.</summary>
    private (DbEntity.Prospect Prospect, DbEntity.ContactPoint Phone) TextableProspect(string? timeZoneId = "America/New_York")
    {
        var prospect = AddProspect(RecruiterA1.Id, timeZoneId: timeZoneId);
        var phone = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, isPrimary: true);
        AddConsent(phone, ChannelConstants.Sms);
        return (prospect, phone);
    }

    // ------------------------------------------------------------------------------------------ allowed

    [Fact]
    public async Task CanContact_ConsentedPersonalPhoneInsideHours_IsAllowedAndNamesThePoint()
    {
        // Arrange
        var (prospect, phone) = TextableProspect();

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.Allowed, result.Reason);
        Assert.Equal(ChannelConstants.Sms, result.Channel);
        Assert.Equal(phone.Id, result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_NobodySignedIn_StillAnswers()
    {
        // Arrange: the dispatcher and webhooks run with no caller.
        var (prospect, _) = TextableProspect();
        SignOut();

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
    }

    // ------------------------------------------------------------------------------------------ consent

    [Fact]
    public async Task CanContact_SmsWithoutAnyConsentRecord_IsDeniedNoConsent()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, result.Reason);
        Assert.Equal(phone.Id, result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_SmsWithWithdrawnConsent_IsDeniedConsentWithdrawn()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms, withdrawn: true);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.ConsentWithdrawn, result.Reason);
    }

    [Fact]
    public async Task CanContact_SmsWithWithdrawnThenFreshGrant_IsAllowed()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms, withdrawn: true);
        AddConsent(phone, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
    }

    [Fact]
    public async Task CanContact_SmsWithPendingConsent_IsDeniedNoConsent()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms, ConsentStatusConstants.Pending);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, result.Reason);
    }

    [Fact]
    public async Task CanContact_SmsWithConsentOnlyForEmailChannel_IsDeniedNoConsent()
    {
        // Arrange: consent is per channel.
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, result.Reason);
    }

    [Fact]
    public async Task CanContact_SmsWithConsentRecordedForAnotherPhone_IsDeniedNoConsent()
    {
        // Arrange: consent is per contact point.
        var prospect = AddProspect(RecruiterA1.Id);
        var first = AddContactPoint(prospect.Id, isPrimary: true);
        var second = AddContactPoint(prospect.Id);
        AddConsent(second, ChannelConstants.Sms);

        // Act
        var forFirst = await _sut.CanContact(prospect.Id, first.Id, ChannelConstants.Sms);
        var forSecond = await _sut.CanContact(prospect.Id, second.Id, ChannelConstants.Sms);

        // Assert
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, forFirst.Reason);
        Assert.True(forSecond.Allowed);
    }

    // ------------------------------------------------------------------------------------------ stage

    [Fact]
    public async Task CanContact_DoNotContactStage_IsDeniedEvenWithConsent()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.DoNotContact);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms);

        // Act
        var sms = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);
        var email = await _sut.CanContact(prospect.Id, ChannelConstants.Email);

        // Assert
        Assert.False(sms.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.DoNotContactStage, sms.Reason);
        Assert.Equal(ContactDecisionReasonConstants.DoNotContactStage, email.Reason);
    }

    [Fact]
    public async Task CanContact_NotInterestedStage_IsNotBlockedByTheStage()
    {
        // Arrange: only Do not contact is terminal; a recruiter may choose to resume with a not-interested prospect.
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.NotInterested);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
    }

    // ------------------------------------------------------------------------------------------ suppression

    [Fact]
    public async Task CanContact_SuppressedPhoneWithConsent_IsDeniedSuppressed()
    {
        // Arrange
        var (prospect, phone) = TextableProspect();
        AddSuppression(ContactPointTypeConstants.Phone, phone.Value, SuppressionReasonConstants.OptOut);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.Suppressed, result.Reason);
    }

    [Fact]
    public async Task CanContact_SameNumberOnAnotherProspectIsSuppressed_IsDenied()
    {
        // Arrange: the list is global, keyed by value, not by prospect.
        var first = AddProspect(RecruiterA1.Id);
        var firstPhone = AddContactPoint(first.Id);
        var second = AddProspect(RecruiterA2.Id);
        var secondPhone = AddContactPoint(second.Id, value: firstPhone.Value);
        AddConsent(secondPhone, ChannelConstants.Sms);
        AddSuppression(ContactPointTypeConstants.Phone, firstPhone.Value, prospectId: first.Id);

        // Act
        var result = await _sut.CanContact(second.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.Suppressed, result.Reason);
    }

    [Fact]
    public async Task CanContact_SuppressedEmail_IsDeniedSuppressedWhileTheConsentedPhoneStillWorks()
    {
        // Arrange: a suppressed email blocks email, not the phone.
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        AddConsent(email, ChannelConstants.Email);
        AddSuppression(ContactPointTypeConstants.Email, email.Value, SuppressionReasonConstants.Unsubscribed);

        // Act
        var emailResult = await _sut.CanContact(prospect.Id, ChannelConstants.Email);
        var smsResult = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.Equal(ContactDecisionReasonConstants.Suppressed, emailResult.Reason);
        Assert.True(smsResult.Allowed);
    }

    [Fact]
    public async Task CanContact_SuppressionOfTheOtherType_DoesNotBlock()
    {
        // Arrange: a suppression of the other type must not match, even when the text is identical.
        var (prospect, phone) = TextableProspect();
        AddSuppression(ContactPointTypeConstants.Email, phone.Value);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
    }

    [Fact]
    public async Task CanContact_PrimaryIsSuppressedButASecondPersonalPhoneIsConsented_UsesTheSecond()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var primary = AddContactPoint(prospect.Id, isPrimary: true);
        AddConsent(primary, ChannelConstants.Sms);
        AddSuppression(ContactPointTypeConstants.Phone, primary.Value);
        var second = AddContactPoint(prospect.Id);
        AddConsent(second, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
        Assert.Equal(second.Id, result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_EveryCandidateRefused_ReturnsTheRefusalOfTheBestCandidate()
    {
        // Arrange: the primary is suppressed, the other has no consent; the answer describes the primary.
        var prospect = AddProspect(RecruiterA1.Id);
        var primary = AddContactPoint(prospect.Id, isPrimary: true);
        AddSuppression(ContactPointTypeConstants.Phone, primary.Value);
        AddContactPoint(prospect.Id);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.Suppressed, result.Reason);
        Assert.Equal(primary.Id, result.ContactPointId);
    }

    // ------------------------------------------------------------------------------------------ practice line

    [Fact]
    public async Task CanContact_OnlyAPracticeLineEvenWithConsent_IsDeniedPracticeLineNotTextable()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var line = AddContactPoint(prospect.Id, kind: ContactPointKindConstants.Practice);
        AddConsent(line, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.PracticeLineNotTextable, result.Reason);
    }

    [Fact]
    public async Task CanContact_PracticeLineIsPrimaryButAPersonalMobileIsConsented_UsesThePersonalMobile()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id, kind: ContactPointKindConstants.Practice, isPrimary: true);
        var mobile = AddContactPoint(prospect.Id);
        AddConsent(mobile, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(result.Allowed);
        Assert.Equal(mobile.Id, result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_PracticeEmailWithConsent_IsAllowed()
    {
        // Arrange: the practice rule is about texting a landline-style office number, not about email.
        var prospect = AddProspect(RecruiterA1.Id);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, kind: ContactPointKindConstants.Practice);
        AddConsent(email, ChannelConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Email);

        // Assert
        Assert.True(result.Allowed);
    }

    // ------------------------------------------------------------------------------------------ quiet hours

    [Fact]
    public async Task CanContact_SmsBeforeEightInTheRecipientsZone_IsDeniedQuietHoursEvenIfItIsDaytimeForTheRecruiter()
    {
        // Arrange: 17:00 UTC is 13:00 in New York but 10:00 in Los Angeles; move the clock so it is 07:00 in Los Angeles.
        var (prospect, _) = TextableProspect("America/Los_Angeles");
        Now = new DateTime(2026, 3, 10, 14, 0, 0, DateTimeKind.Utc);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.QuietHours, result.Reason);
    }

    [Fact]
    public async Task CanContact_TheSameInstantForTwoZones_IsAllowedInOneAndDeniedInTheOther()
    {
        // Arrange: 14:00 UTC is 10:00 in New York and 07:00 in Los Angeles.
        Now = new DateTime(2026, 3, 10, 14, 0, 0, DateTimeKind.Utc);
        var (east, _) = TextableProspect("America/New_York");
        var (west, _) = TextableProspect("America/Los_Angeles");

        // Act
        var eastResult = await _sut.CanContact(east.Id, ChannelConstants.Sms);
        var westResult = await _sut.CanContact(west.Id, ChannelConstants.Sms);

        // Assert
        Assert.True(eastResult.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.QuietHours, westResult.Reason);
    }

    [Fact]
    public async Task CanContact_SmsAtNinePmInTheRecipientsZone_IsDeniedAndAtTenToNineIsAllowed()
    {
        // Arrange: New York is UTC-4 on 10 March 2026.
        var (prospect, _) = TextableProspect("America/New_York");

        // Act / Assert
        Now = new DateTime(2026, 3, 11, 0, 59, 0, DateTimeKind.Utc);   // 20:59 local
        Assert.True((await _sut.CanContact(prospect.Id, ChannelConstants.Sms)).Allowed);

        Now = new DateTime(2026, 3, 11, 1, 0, 0, DateTimeKind.Utc);    // 21:00 local
        Assert.Equal(ContactDecisionReasonConstants.QuietHours, (await _sut.CanContact(prospect.Id, ChannelConstants.Sms)).Reason);
    }

    [Fact]
    public async Task CanContact_SmsToAProspectWithNoTimeZone_IsDeniedTimeZoneUnknown()
    {
        // Arrange
        var (prospect, phone) = TextableProspect(timeZoneId: null);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.TimeZoneUnknown, result.Reason);
        Assert.Equal(phone.Id, result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_SmsToAProspectWithANonsenseTimeZone_IsDeniedTimeZoneUnknown()
    {
        // Arrange
        var (prospect, _) = TextableProspect("Not/AZone");

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.Equal(ContactDecisionReasonConstants.TimeZoneUnknown, result.Reason);
    }

    [Fact]
    public async Task CanContact_EmailInTheMiddleOfTheNight_IsNotBlockedByQuietHours()
    {
        // Arrange: 07:00 UTC is 03:00 in New York.
        Now = new DateTime(2026, 3, 10, 7, 0, 0, DateTimeKind.Utc);
        var prospect = AddProspect(RecruiterA1.Id);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        AddConsent(email, ChannelConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Email);

        // Assert
        Assert.True(result.Allowed);
        Assert.Equal(email.Id, result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_EmailToAProspectWithNoTimeZone_IsAllowed()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, timeZoneId: null);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        AddConsent(email, ChannelConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Email);

        // Assert
        Assert.True(result.Allowed);
    }

    // ------------------------------------------------------------------------------------------ email

    [Fact]
    public async Task CanContact_EmailWithoutConsent_IsDeniedNoConsent()
    {
        // Arrange: every email is treated as marketing, so email needs consent too.
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Email);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, result.Reason);
    }

    [Fact]
    public async Task CanContact_EmailWithWithdrawnConsent_IsDeniedConsentWithdrawn()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        AddConsent(email, ChannelConstants.Email, withdrawn: true);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Email);

        // Assert
        Assert.Equal(ContactDecisionReasonConstants.ConsentWithdrawn, result.Reason);
    }

    // ------------------------------------------------------------------------------------------ contact points

    [Fact]
    public async Task CanContact_NoPhoneAtAll_IsDeniedNoContactPoint()
    {
        // Arrange: an email address does not satisfy the SMS channel.
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoContactPoint, result.Reason);
        Assert.Null(result.ContactPointId);
    }

    [Fact]
    public async Task CanContact_InactivePhoneWithConsent_IsDeniedContactPointInactive()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id, isActive: false);
        AddConsent(phone, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.ContactPointInactive, result.Reason);
    }

    [Fact]
    public async Task CanContact_NamedContactPointBelongsToAnotherProspect_IsDeniedNoContactPoint()
    {
        // Arrange
        var (prospect, _) = TextableProspect();
        var other = AddProspect(RecruiterA1.Id);
        var otherPhone = AddContactPoint(other.Id);
        AddConsent(otherPhone, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, otherPhone.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoContactPoint, result.Reason);
    }

    [Fact]
    public async Task CanContact_NamedContactPointIsAnEmailButChannelIsSms_IsDeniedNoContactPoint()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        AddConsent(email, ChannelConstants.Email);

        // Act
        var result = await _sut.CanContact(prospect.Id, email.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoContactPoint, result.Reason);
    }

    [Fact]
    public async Task CanContact_NamedContactPointIsRefusedEvenIfAnotherPointWouldPass_ChecksOnlyThatPoint()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var unconsented = AddContactPoint(prospect.Id);
        var consented = AddContactPoint(prospect.Id);
        AddConsent(consented, ChannelConstants.Sms);

        // Act
        var result = await _sut.CanContact(prospect.Id, unconsented.Id, ChannelConstants.Sms);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoConsent, result.Reason);
        Assert.Equal(unconsented.Id, result.ContactPointId);
    }

    // ------------------------------------------------------------------------------------------ edges

    [Fact]
    public async Task CanContact_ChannelUnknown_IsDeniedUnsupportedChannel()
    {
        // Arrange
        var (prospect, _) = TextableProspect();

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Unknown);

        // Assert
        Assert.False(result.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.UnsupportedChannel, result.Reason);
    }

    [Fact]
    public async Task CanContact_ProspectDoesNotExist_ThrowsEntityNotFound()
    {
        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.CanContact(Guid.NewGuid(), ChannelConstants.Sms));
    }

    [Fact]
    public async Task CanContact_DenialMessages_DoNotContainTheContactValue()
    {
        // Arrange: messages end up in logs and on screen.
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddSuppression(ContactPointTypeConstants.Phone, phone.Value);

        // Act
        var result = await _sut.CanContact(prospect.Id, ChannelConstants.Sms);

        // Assert
        Assert.DoesNotContain(phone.Value, result.Message);
    }
}
