using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Suppression.Services;

public class SuppressionServiceTests : TestBase
{
    private readonly SuppressionService _sut;

    public SuppressionServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<SuppressionService>(access);
    }

    private static CreateSuppressionModel NewPhone(string value = "(404) 555-0142")
        => new() { Type = ContactPointTypeConstants.Phone, Value = value, Reason = SuppressionReasonConstants.OptOut };

    [Fact]
    public async Task Create_Admin_StoresTheNormalisedValueAndWhoAddedIt()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Create(NewPhone());

        // Assert
        Assert.Equal("+14045550142", result.NormalizedValue);
        Assert.Equal(ContactPointTypeConstants.Phone, result.Type);
        Assert.Equal(SuppressionReasonConstants.OptOut, result.Reason);
        Assert.Equal(Admin.Id, result.AddedByUserId);
    }

    [Fact]
    public async Task Create_Email_StoresLowerCase()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Create(new CreateSuppressionModel
        {
            Type = ContactPointTypeConstants.Email,
            Value = " Someone@Example.COM ",
            Reason = SuppressionReasonConstants.Unsubscribed,
        });

        // Assert
        Assert.Equal("someone@example.com", result.NormalizedValue);
    }

    [Fact]
    public async Task Create_SameValueWrittenDifferently_ThrowsEntityExists()
    {
        // Arrange
        SignInAs(Admin.Id);
        await _sut.Create(NewPhone("(404) 555-0142"));

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Create(NewPhone("404-555-0142")));
    }

    [Fact]
    public async Task Create_SamePhoneTextAsAnEmailType_IsAnotherEntryNotADuplicate()
    {
        // Arrange: duplicates are per type and value.
        SignInAs(Admin.Id);
        context.Suppression.Add(new DbEntity.Suppression { Type = ContactPointTypeConstants.Email, NormalizedValue = "+14045550142", Reason = SuppressionReasonConstants.Manual });
        await context.SaveChangesAsync();

        // Act
        var result = await _sut.Create(NewPhone());

        // Assert
        Assert.Equal(ContactPointTypeConstants.Phone, result.Type);
    }

    [Fact]
    public async Task Create_ValueThatCannotBeNormalised_Throws()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewPhone("hello")));
    }

    [Fact]
    public async Task Create_ReasonBounced_ThrowsBecauseOnlyTheSystemRecordsBounces()
    {
        // Arrange
        SignInAs(Admin.Id);
        var model = NewPhone();
        model.Reason = SuppressionReasonConstants.Bounced;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Theory]
    [InlineData(UserRoleConstants.TeamLead)]
    [InlineData(UserRoleConstants.Recruiter)]
    [InlineData(UserRoleConstants.Viewer)]
    public async Task Create_NonAdmin_ThrowsForbidden(UserRoleConstants role)
    {
        // Arrange
        var user = role switch
        {
            UserRoleConstants.TeamLead => TeamLead,
            UserRoleConstants.Recruiter => RecruiterA1,
            _ => Viewer,
        };
        SignInAs(user.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewPhone()));
        Assert.Empty(await context.Suppression.ToListAsync());
    }

    [Fact]
    public async Task Create_Anonymous_ThrowsUnauthorized()
    {
        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Create(NewPhone()));
    }

    [Fact]
    public async Task Get_Admin_ListsEntries()
    {
        // Arrange
        AddSuppression(ContactPointTypeConstants.Phone, "+14045550101");
        AddSuppression(ContactPointTypeConstants.Email, "a@example.com", SuppressionReasonConstants.Unsubscribed);
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Get(new SuppressionListQueryModel());

        // Assert
        Assert.Equal(2, result.TotalItems);
    }

    [Fact]
    public async Task Get_TypeFilter_Narrows()
    {
        // Arrange
        AddSuppression(ContactPointTypeConstants.Phone, "+14045550101");
        AddSuppression(ContactPointTypeConstants.Email, "a@example.com");
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Get(new SuppressionListQueryModel { TypeFilter = [ContactPointTypeConstants.Email] });

        // Assert
        var item = Assert.Single(result.Items);
        Assert.Equal("a@example.com", item.NormalizedValue);
    }

    [Fact]
    public async Task Get_Recruiter_ThrowsForbidden()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get(new SuppressionListQueryModel()));
    }

    [Fact]
    public async Task Delete_Admin_RemovesTheEntry()
    {
        // Arrange
        var entry = AddSuppression(ContactPointTypeConstants.Phone, "+14045550101");
        SignInAs(Admin.Id);

        // Act
        await _sut.Delete(entry.Id);

        // Assert
        Assert.Empty(await context.Suppression.ToListAsync());
    }

    [Fact]
    public async Task Delete_TeamLead_ThrowsForbiddenAndKeepsTheEntry()
    {
        // Arrange
        var entry = AddSuppression(ContactPointTypeConstants.Phone, "+14045550101");
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Delete(entry.Id));
        Assert.Equal(1, await context.Suppression.CountAsync());
    }

    [Fact]
    public async Task Delete_UnknownId_ThrowsEntityNotFound()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Delete(Guid.NewGuid()));
    }
}
