using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Unsubscribe.Services;

public class UnsubscribeServiceTests : InboundTestBase
{
    private readonly UnsubscribeService _sut;

    public UnsubscribeServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = Unsubscribe;
    }

    private static string TokenFor(DbEntity.ContactPoint point) => UnsubscribeToken.Create(UnsubscribeKey, point.Id);

    // ------------------------------------------------------------------------------- one-click

    [Fact]
    public async Task Execute_OneClickWithAGenuineToken_WithdrawsEmailConsentAndSuppressesInOneSave()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Execute(TokenFor(texted.Point));

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(result.Message));

        var consent = await Reload(texted.Consent);
        Assert.Equal(ConsentStatusConstants.Withdrawn, consent.Status);
        Assert.Equal(Now, consent.WithdrawnTimestamp);

        var suppression = Assert.Single(await Suppressions());
        Assert.Equal(ContactPointTypeConstants.Email, suppression.Type);
        Assert.Equal("pat@example.com", suppression.NormalizedValue);
        Assert.Equal(SuppressionReasonConstants.Unsubscribed, suppression.Reason);
        Assert.Equal(texted.Prospect.Id, suppression.ProspectId);
        Assert.Null(suppression.AddedByUserId);

        var note = Assert.Single(await Activities());
        Assert.Equal(ActivityTypeConstants.Note, note.Type);
        Assert.Equal(texted.Prospect.Id, note.ProspectId);
        Assert.Null(note.LoggedByUserId);
    }

    [Fact]
    public async Task Execute_ThenTheGate_TheAddressCanNoLongerBeEmailed()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var gate = GetService<ContactGateService>();
        context.ChangeTracker.Clear();
        Assert.True((await gate.CanContact(texted.Prospect.Id, ChannelConstants.Email)).Allowed);

        // Act
        await _sut.Execute(TokenFor(texted.Point));

        // Assert
        var decision = await gate.CanContact(texted.Prospect.Id, ChannelConstants.Email);
        Assert.False(decision.Allowed);
    }

    [Fact]
    public async Task Execute_Twice_ChangesNothingTheSecondTime()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        var token = TokenFor(texted.Point);
        await _sut.Execute(token);

        // Act
        Now = Noon.AddDays(1);
        var again = await _sut.Execute(token);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(again.Message));
        Assert.Single(await Suppressions());
        Assert.Single(await Activities());
        Assert.Equal(Noon, (await Reload(texted.Consent)).WithdrawnTimestamp);
    }

    [Fact]
    public async Task Execute_LeavesTextConsentAndSequencesAlone()
    {
        // Arrange: the same prospect also consented to texts and is enrolled
        var texted = AddEmailed(RecruiterA1.Id);
        var phone = AddContactPoint(texted.Prospect.Id, ContactPointTypeConstants.Phone, "+14045550123");
        var smsConsent = AddConsent(phone, ChannelConstants.Sms);
        var enrollment = AddEnrolment(texted.Prospect.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.Execute(TokenFor(texted.Point));

        // Assert
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(smsConsent)).Status);
        Assert.Equal(EnrollmentStatusConstants.Active, (await Reload(enrollment)).Status);
        Assert.Single(await Suppressions());
    }

    [Fact]
    public async Task Execute_AnAddressAlreadySuppressed_KeepsTheEarlierEntryButStillWithdrawsConsent()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        AddSuppression(ContactPointTypeConstants.Email, "pat@example.com", SuppressionReasonConstants.Manual);
        context.ChangeTracker.Clear();

        // Act
        await _sut.Execute(TokenFor(texted.Point));

        // Assert
        Assert.Equal(SuppressionReasonConstants.Manual, Assert.Single(await Suppressions()).Reason);
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(texted.Consent)).Status);
    }

    [Fact]
    public async Task Execute_AlsoWithdrawsTheSameAddressOnAnotherProspect()
    {
        // Arrange
        var first = AddEmailed(RecruiterA1.Id, "shared@example.com");
        var second = AddEmailed(RecruiterA2.Id, "shared@example.com");
        context.ChangeTracker.Clear();

        // Act
        await _sut.Execute(TokenFor(first.Point));

        // Assert
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(first.Consent)).Status);
        Assert.Equal(ConsentStatusConstants.Withdrawn, (await Reload(second.Consent)).Status);
        Assert.Single(await Suppressions());
    }

    // ------------------------------------------------------------------------------- nothing is revealed

    [Fact]
    public async Task Execute_ABadToken_GivesTheSameAnswerAsAGoodOne_AndChangesNothing()
    {
        // Arrange
        var good = AddEmailed(RecruiterA1.Id, "good@example.com");
        var untouched = AddEmailed(RecruiterA2.Id, "other@example.com");
        context.ChangeTracker.Clear();
        var goodAnswer = await _sut.Execute(TokenFor(good.Point));
        var suppressionsAfterGood = (await Suppressions()).Count;

        // Act
        var forged = await _sut.Execute(UnsubscribeToken.Create(new string('x', 40), untouched.Point.Id));
        var garbage = await _sut.Execute("not-a-token");
        var unknownPoint = await _sut.Execute(UnsubscribeToken.Create(UnsubscribeKey, Guid.NewGuid()));
        var empty = await _sut.Execute(string.Empty);

        // Assert: identical text, nothing else written
        foreach (var answer in new[] { forged, garbage, unknownPoint, empty })
            Assert.Equal(goodAnswer.Message, answer.Message);

        Assert.Equal(suppressionsAfterGood, (await Suppressions()).Count);
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(untouched.Consent)).Status);
    }

    [Fact]
    public async Task Execute_ATokenForAPhoneContactPoint_ChangesNothing()
    {
        // Arrange: a genuine token, but it names a phone number, not an email address
        var texted = AddTexted(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Execute(TokenFor(texted.Point));

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Assert.Empty(await Suppressions());
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(texted.Consent)).Status);
    }

    [Fact]
    public async Task Execute_WithNoSigningKeyConfigured_TreatsEveryTokenAsInvalid()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        var token = TokenFor(texted.Point);
        Settings.UnsubscribeSigningKey = string.Empty;
        context.ChangeTracker.Clear();

        // Act
        var result = await Unsubscribe.Execute(token);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Assert.Empty(await Suppressions());
    }

    // ------------------------------------------------------------------------------- the confirmation page

    [Fact]
    public async Task Get_ChangesNothing_AndIsTheSameForAnyToken()
    {
        // Arrange
        var texted = AddEmailed(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var good = await _sut.Get(TokenFor(texted.Point));
        var bad = await _sut.Get("garbage");

        // Assert
        Assert.Equal(good.Message, bad.Message);
        Assert.False(string.IsNullOrWhiteSpace(good.Message));
        Assert.Empty(await Suppressions());
        Assert.Empty(await Activities());
        Assert.Equal(ConsentStatusConstants.Granted, (await Reload(texted.Consent)).Status);
    }
}
