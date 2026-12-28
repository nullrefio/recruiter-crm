using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.ContactPoint.Services;

public class ContactPointServiceTests : TestBase
{
    private readonly ContactPointService _sut;

    public ContactPointServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<ContactPointService>(access);
    }

    private static CreateContactPointModel NewPhone(string value = "(404) 555-0142", bool primary = false)
        => new() { Type = ContactPointTypeConstants.Phone, Value = value, IsPrimary = primary };

    private static CreateContactPointModel NewEmail(string value = "Dr.Who@Example.com", bool primary = false)
        => new() { Type = ContactPointTypeConstants.Email, Value = value, IsPrimary = primary };

    [Fact]
    public async Task Create_Phone_StoresE164AndKeepsWhatWasTyped()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Create(prospect.Id, NewPhone());

        // Assert
        Assert.Equal("+14045550142", result.Value);
        Assert.Equal("(404) 555-0142", result.EnteredValue);
        Assert.Equal(ContactPointSourceConstants.Entered, result.Source);
        Assert.False(result.IsVerified);
        Assert.True(result.IsActive);
        Assert.False(result.IsSuppressed);
    }

    [Fact]
    public async Task Create_Email_StoresTrimmedLowerCase()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Create(prospect.Id, NewEmail("  Dr.Who@Example.com "));

        // Assert
        Assert.Equal("dr.who@example.com", result.Value);
    }

    [Fact]
    public async Task Create_FirstPointOfATypeWithoutAskingForPrimary_BecomesPrimary()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var first = await _sut.Create(prospect.Id, NewPhone("404-555-0101"));
        var second = await _sut.Create(prospect.Id, NewPhone("404-555-0102"));

        // Assert
        Assert.True(first.IsPrimary);
        Assert.False(second.IsPrimary);
    }

    [Fact]
    public async Task Create_AskingForPrimary_ClearsThePreviousPrimaryOfTheSameTypeOnly()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        var phone = await _sut.Create(prospect.Id, NewPhone("404-555-0101"));
        var email = await _sut.Create(prospect.Id, NewEmail("a@example.com"));

        // Act
        var newer = await _sut.Create(prospect.Id, NewPhone("404-555-0102", primary: true));

        // Assert
        var all = (await _sut.Get(prospect.Id)).Items.ToDictionary(x => x.ContactPointId);
        Assert.True(newer.IsPrimary);
        Assert.False(all[phone.ContactPointId].IsPrimary);
        Assert.True(all[email.ContactPointId].IsPrimary);
    }

    [Fact]
    public async Task Create_SameNumberWrittenDifferently_ThrowsEntityExists()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        await _sut.Create(prospect.Id, NewPhone("(404) 555-0142"));

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Create(prospect.Id, NewPhone("404.555.0142")));
    }

    [Fact]
    public async Task Create_SameNumberOnAnotherProspect_IsAllowed()
    {
        // Arrange: uniqueness is per prospect. The suppression list is what is global.
        var first = AddProspect(RecruiterA1.Id);
        var second = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        await _sut.Create(first.Id, NewPhone());

        // Act
        var result = await _sut.Create(second.Id, NewPhone());

        // Assert
        Assert.Equal(second.Id, result.ProspectId);
    }

    [Theory]
    [InlineData("555-0142")]
    [InlineData("not a number")]
    [InlineData("")]
    public async Task Create_PhoneThatCannotBeNormalised_Throws(string value)
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(prospect.Id, NewPhone(value)));
        Assert.Empty(await context.ContactPoint.ToListAsync());
    }

    [Fact]
    public async Task Create_EmailWithoutADomain_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(prospect.Id, NewEmail("someone@")));
    }

    [Fact]
    public async Task Create_SourceNppes_ThrowsBecauseOnlySourcingMayUseIt()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        var model = NewPhone();
        model.Source = ContactPointSourceConstants.Nppes;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(prospect.Id, model));
    }

    [Fact]
    public async Task Create_ValueAlreadySuppressed_IsAddedAndFlagged()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddSuppression(ContactPointTypeConstants.Phone, "+14045550142", SuppressionReasonConstants.OptOut);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Create(prospect.Id, NewPhone());

        // Assert
        Assert.True(result.IsSuppressed);
    }

    [Fact]
    public async Task Create_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Create(theirs.Id, NewPhone()));
    }

    [Fact]
    public async Task Create_Viewer_ThrowsForbidden()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(prospect.Id, NewPhone()));
    }

    [Fact]
    public async Task Get_ListsPrimaryFirstAndFlagsSuppressedValues()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var plain = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone);
        var primary = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, isPrimary: true);
        AddSuppression(ContactPointTypeConstants.Phone, plain.Value);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(prospect.Id);

        // Assert
        Assert.Equal(new[] { primary.Id, plain.Id }, result.Items.Select(x => x.ContactPointId));
        Assert.False(result.Items.First().IsSuppressed);
        Assert.True(result.Items.Last().IsSuppressed);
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

    [Fact]
    public async Task Get_TeamLeadForATeammatesProspect_ReturnsThePoints()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Get(prospect.Id);

        // Assert
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task Update_Deactivate_KeepsTheRowAndChangesTheFlag()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var point = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Update(prospect.Id, point.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsActive = false });

        // Assert
        Assert.False(result.IsActive);
        Assert.Equal(1, await context.ContactPoint.CountAsync());
    }

    [Fact]
    public async Task Update_MakePrimary_ClearsTheOtherPrimaryOfTheSameType()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var oldPrimary = AddContactPoint(prospect.Id, isPrimary: true);
        var other = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.Update(prospect.Id, other.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsPrimary = true, IsActive = true });

        // Assert
        context.ChangeTracker.Clear();
        Assert.False((await context.ContactPoint.FindAsync(oldPrimary.Id))!.IsPrimary);
        Assert.True((await context.ContactPoint.FindAsync(other.Id))!.IsPrimary);
    }

    [Fact]
    public async Task Update_PrimaryButInactive_ThrowsValidation()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var point = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Update(prospect.Id, point.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsPrimary = true, IsActive = false }));
    }

    [Fact]
    public async Task Update_MarkVerified_StampsTheTimeAndUnverifyingClearsIt()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var point = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var verified = await _sut.Update(prospect.Id, point.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsActive = true, IsVerified = true });
        var unverified = await _sut.Update(prospect.Id, point.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsActive = true, IsVerified = false });

        // Assert
        Assert.True(verified.IsVerified);
        Assert.NotNull(verified.VerifiedTimestamp);
        Assert.False(unverified.IsVerified);
        Assert.Null(unverified.VerifiedTimestamp);
    }

    [Fact]
    public async Task Update_PointOfAnotherProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id);
        var other = AddProspect(RecruiterA1.Id);
        var point = AddContactPoint(other.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Update(mine.Id, point.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsActive = true }));
    }

    [Fact]
    public async Task Update_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        var point = AddContactPoint(theirs.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Update(theirs.Id, point.Id,
            new UpdateContactPointModel { Kind = ContactPointKindConstants.Personal, IsActive = true }));
    }
}
