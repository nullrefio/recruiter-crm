using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Prospect.Services;

public class ProspectServiceTests : TestBase
{
    private readonly ProspectService _sut;

    public ProspectServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        Now = new DateTime(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);
        var gate = GetService<ContactGateService>();
        var points = GetService<ContactPointService>(access);
        _sut = GetService<ProspectService>(access, gate, points);
    }

    private static CreateProspectModel NewProspect(string lastName = "Okafor", string? state = "GA")
        => new() { FirstName = "Ada", LastName = lastName, StateCode = state };

    // ------------------------------------------------------------------------------------------ list scope

    [Fact]
    public async Task Get_Recruiter_SeesOnlyOwnProspects()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id, "Mine");
        AddProspect(RecruiterA2.Id, "Teammates");
        AddProspect(RecruiterB1.Id, "OtherTeams");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel());

        // Assert
        var item = Assert.Single(result.Items);
        Assert.Equal(mine.Id, item.ProspectId);
    }

    [Fact]
    public async Task Get_TeamLead_SeesTheTeamsProspectsButNotAnotherTeams()
    {
        // Arrange
        AddProspect(RecruiterA1.Id, "A1");
        AddProspect(RecruiterA2.Id, "A2");
        AddProspect(TeamLead.Id, "Lead");
        AddProspect(RecruiterB1.Id, "B1");
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel());

        // Assert
        Assert.Equal(new[] { "A1", "A2", "Lead" }, result.Items.Select(x => x.LastName).OrderBy(x => x));
    }

    [Fact]
    public async Task Get_Admin_SeesEveryProspect()
    {
        // Arrange
        AddProspect(RecruiterA1.Id);
        AddProspect(RecruiterB1.Id);
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel());

        // Assert
        Assert.Equal(2, result.TotalItems);
    }

    [Fact]
    public async Task Get_Viewer_IsScopedLikeARecruiter()
    {
        // Arrange
        AddProspect(RecruiterA1.Id);
        var own = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel());

        // Assert
        Assert.Equal(own.Id, Assert.Single(result.Items).ProspectId);
    }

    [Fact]
    public async Task Get_OwnerFilterNamingSomeoneElse_CannotWidenTheScope()
    {
        // Arrange
        AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel { OwnerFilter = [RecruiterA2.Id] });

        // Assert
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Get_StageFilter_Narrows()
    {
        // Arrange
        AddProspect(RecruiterA1.Id, "NewOne", ProspectStageConstants.New);
        var engaged = AddProspect(RecruiterA1.Id, "EngagedOne", ProspectStageConstants.Engaged);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel { StageFilter = [ProspectStageConstants.Engaged] });

        // Assert
        Assert.Equal(engaged.Id, Assert.Single(result.Items).ProspectId);
    }

    [Fact]
    public async Task Get_StateFilter_Narrows()
    {
        // Arrange
        AddProspect(RecruiterA1.Id, "InGeorgia", stateCode: "GA");
        var ohio = AddProspect(RecruiterA1.Id, "InOhio", stateCode: "OH");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel { StateFilter = ["OH"] });

        // Assert
        Assert.Equal(ohio.Id, Assert.Single(result.Items).ProspectId);
    }

    [Fact]
    public async Task Get_Row_CarriesTheOwnersName()
    {
        // Arrange
        AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new ProspectListQueryModel());

        // Assert
        Assert.Equal($"{RecruiterA1.FirstName} {RecruiterA1.LastName}", Assert.Single(result.Items).OwnerName);
    }

    [Fact]
    public async Task Get_Anonymous_ThrowsUnauthorized()
    {
        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Get(new ProspectListQueryModel()));
    }

    // ------------------------------------------------------------------------------------------ find

    [Fact]
    public async Task Find_OwnProspect_ReturnsItWithItsContactPoints()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, "Okafor");
        var phone = AddContactPoint(prospect.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(prospect.Id);

        // Assert
        Assert.Equal("Okafor", result.LastName);
        Assert.Equal(phone.Id, Assert.Single(result.ContactPoints).ContactPointId);
    }

    [Fact]
    public async Task Find_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(theirs.Id));
    }

    [Fact]
    public async Task Find_TeamLeadForAProspectOfAnotherTeam_ThrowsEntityNotFound()
    {
        // Arrange
        var other = AddProspect(RecruiterB1.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(other.Id));
    }

    [Fact]
    public async Task Find_TeamLeadForATeammatesProspect_ReturnsIt()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Get(prospect.Id);

        // Assert
        Assert.Equal(prospect.Id, result.ProspectId);
    }

    [Fact]
    public async Task Find_Admin_ReturnsAnyProspect()
    {
        // Arrange
        var prospect = AddProspect(RecruiterB1.Id);
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Get(prospect.Id);

        // Assert
        Assert.Equal(prospect.Id, result.ProspectId);
    }

    // ------------------------------------------------------------------------------------------ create

    [Fact]
    public async Task Create_Recruiter_OwnsItInTheNewStageWithTheZoneFromTheState()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Create(NewProspect(state: "ga"));

        // Assert
        Assert.Equal(RecruiterA1.Id, result.OwnerUserId);
        Assert.Equal(ProspectStageConstants.New, result.Stage);
        Assert.Equal("GA", result.StateCode);
        Assert.Equal("America/New_York", result.TimeZoneId);
        Assert.NotNull(result.StageChangedTimestamp);
    }

    [Fact]
    public async Task Create_StateSpanningZonesAndNoZoneGiven_LeavesTheZoneUnknown()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Create(NewProspect(state: "TX"));

        // Assert
        Assert.Null(result.TimeZoneId);
    }

    [Fact]
    public async Task Create_ExplicitZone_IsKept()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        var model = NewProspect(state: "TX");
        model.TimeZoneId = "America/Denver";

        // Act
        var result = await _sut.Create(model);

        // Assert
        Assert.Equal("America/Denver", result.TimeZoneId);
    }

    [Fact]
    public async Task Create_NotATimeZone_ThrowsValidation()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        var model = NewProspect();
        model.TimeZoneId = "Mars/Olympus";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
        Assert.Empty(await context.Prospect.Where(x => x.LastName == "Okafor").ToListAsync());
    }

    [Fact]
    public async Task Create_NpiThatIsNotTenDigits_ThrowsValidation()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        var model = NewProspect();
        model.Npi = "12345";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_NpiOfAnExistingProspectOwnedByAnother_ThrowsEntityExists()
    {
        // Arrange
        AddProspect(RecruiterB1.Id, npi: "1234567893");
        SignInAs(RecruiterA1.Id);
        var model = NewProspect();
        model.Npi = "1234567893";

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_RecruiterAssigningToSomeoneElse_ThrowsForbidden()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        var model = NewProspect();
        model.OwnerUserId = RecruiterA2.Id;

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_RecruiterNamingThemselvesAsOwner_IsFine()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        var model = NewProspect();
        model.OwnerUserId = RecruiterA1.Id;

        // Act
        var result = await _sut.Create(model);

        // Assert
        Assert.Equal(RecruiterA1.Id, result.OwnerUserId);
    }

    [Fact]
    public async Task Create_TeamLeadAssigningToATeammate_Works()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewProspect();
        model.OwnerUserId = RecruiterA2.Id;

        // Act
        var result = await _sut.Create(model);

        // Assert
        Assert.Equal(RecruiterA2.Id, result.OwnerUserId);
    }

    [Fact]
    public async Task Create_TeamLeadAssigningToAnotherTeam_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewProspect();
        model.OwnerUserId = RecruiterB1.Id;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_AdminAssigningToAnyRecruiter_Works()
    {
        // Arrange
        SignInAs(Admin.Id);
        var model = NewProspect();
        model.OwnerUserId = RecruiterB1.Id;

        // Act
        var result = await _sut.Create(model);

        // Assert
        Assert.Equal(RecruiterB1.Id, result.OwnerUserId);
    }

    [Fact]
    public async Task Create_AssigningToAViewer_Throws()
    {
        // Arrange
        SignInAs(Admin.Id);
        var model = NewProspect();
        model.OwnerUserId = Viewer.Id;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_AssigningToADeactivatedUser_Throws()
    {
        // Arrange
        var gone = AddUser(UserRoleConstants.Recruiter, TeamA.Id, isActive: false);
        SignInAs(Admin.Id);
        var model = NewProspect();
        model.OwnerUserId = gone.Id;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_Viewer_ThrowsForbidden()
    {
        // Arrange
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewProspect()));
    }

    [Fact]
    public async Task Create_InactiveBrand_Throws()
    {
        // Arrange
        var brand = AddBrand();
        brand.IsActive = false;
        context.SaveChanges();
        SignInAs(RecruiterA1.Id);
        var model = NewProspect();
        model.BrandId = brand.Id;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    // ------------------------------------------------------------------------------------------ update

    [Fact]
    public async Task Update_ChangesTheTypedFieldsAndLeavesOwnerStageAndNpiAlone()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, "Old", ProspectStageConstants.Engaged, npi: "1234567893");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Update(prospect.Id, new UpdateProspectModel
        {
            FirstName = "Grace",
            LastName = "New",
            City = "Atlanta",
            StateCode = "ga",
            Notes = "Prefers evenings.",
        });

        // Assert
        Assert.Equal("Grace", result.FirstName);
        Assert.Equal("New", result.LastName);
        Assert.Equal("Atlanta", result.City);
        Assert.Equal("GA", result.StateCode);
        Assert.Equal("Prefers evenings.", result.Notes);
        Assert.Equal(RecruiterA1.Id, result.OwnerUserId);
        Assert.Equal(ProspectStageConstants.Engaged, result.Stage);
        Assert.Equal("1234567893", result.Npi);
    }

    [Fact]
    public async Task Update_AnotherRecruitersProspect_ThrowsEntityNotFoundAndChangesNothing()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id, "Theirs");
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Update(theirs.Id, new UpdateProspectModel { FirstName = "X", LastName = "Y" }));
        Assert.Equal("Theirs", (await context.Prospect.AsNoTracking().SingleAsync(x => x.Id == theirs.Id)).LastName);
    }

    [Fact]
    public async Task Update_Viewer_ThrowsForbidden()
    {
        // Arrange
        var own = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Update(own.Id, new UpdateProspectModel { FirstName = "X", LastName = "Y" }));
    }

    [Fact]
    public async Task Update_TeamLeadForATeammatesProspect_Works()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Update(prospect.Id, new UpdateProspectModel { FirstName = "Edited", LastName = "ByLead" });

        // Assert
        Assert.Equal("Edited", result.FirstName);
    }

    // ------------------------------------------------------------------------------------------ stage

    [Fact]
    public async Task ChangeStage_ToEngaged_SetsTheStageAndStampsTheTime()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        Now = Now.AddHours(5);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.Engaged });

        // Assert
        Assert.Equal(ProspectStageConstants.Engaged, result.Stage);
        Assert.Equal(Now, (await context.Prospect.AsNoTracking().SingleAsync(x => x.Id == prospect.Id)).StageChangedTimestamp);
    }

    [Fact]
    public async Task ChangeStage_ToHandedOff_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.HandedOff }));
    }

    [Fact]
    public async Task ChangeStage_FromHandedOff_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.HandedOff);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.Interested }));
    }

    [Fact]
    public async Task ChangeStage_ToUnknown_ThrowsValidation()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.Unknown }));
    }

    [Fact]
    public async Task ChangeStage_SameStage_ChangesNothing()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.Engaged);
        var before = prospect.StageChangedTimestamp;
        Now = Now.AddDays(1);
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.Engaged });

        // Assert
        Assert.Equal(before, (await context.Prospect.AsNoTracking().SingleAsync(x => x.Id == prospect.Id)).StageChangedTimestamp);
    }

    [Fact]
    public async Task ChangeStage_ToDoNotContact_SuppressesEveryContactPointInTheSameSave()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone);
        var email = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email);
        var bounced = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, isActive: false);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.ChangeStage(prospect.Id,
            new ChangeProspectStageModel { Stage = ProspectStageConstants.DoNotContact, Reason = "Asked not to be contacted" });

        // Assert
        Assert.Equal(ProspectStageConstants.DoNotContact, result.Stage);
        var suppressions = await context.Suppression.AsNoTracking().ToListAsync();
        Assert.Equal(3, suppressions.Count);
        Assert.Contains(suppressions, x => x.Type == ContactPointTypeConstants.Phone && x.NormalizedValue == phone.Value);
        Assert.Contains(suppressions, x => x.Type == ContactPointTypeConstants.Email && x.NormalizedValue == email.Value);
        Assert.Contains(suppressions, x => x.NormalizedValue == bounced.Value);
        Assert.All(suppressions, x =>
        {
            Assert.Equal(prospect.Id, x.ProspectId);
            Assert.Equal(RecruiterA1.Id, x.AddedByUserId);
            Assert.Equal("Asked not to be contacted", x.Detail);
        });
    }

    [Fact]
    public async Task ChangeStage_ToDoNotContact_DoesNotDuplicateAnExistingSuppression()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone);
        AddSuppression(ContactPointTypeConstants.Phone, phone.Value, SuppressionReasonConstants.OptOut);
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.DoNotContact });

        // Assert
        Assert.Equal(1, await context.Suppression.CountAsync());
    }

    [Fact]
    public async Task ChangeStage_ToDoNotContact_ThenTheGateRefusesEveryChannel()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.DoNotContact });
        var contactability = await _sut.GetContactability(prospect.Id);

        // Assert
        Assert.False(contactability.Sms.Allowed);
        Assert.False(contactability.Email.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.DoNotContactStage, contactability.Sms.Reason);
    }

    [Fact]
    public async Task ChangeStage_LeavingDoNotContactAsRecruiter_ThrowsForbidden()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.DoNotContact);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.New }));
        Assert.Equal(ProspectStageConstants.DoNotContact, (await context.Prospect.AsNoTracking().SingleAsync(x => x.Id == prospect.Id)).Stage);
    }

    [Fact]
    public async Task ChangeStage_LeavingDoNotContactAsAdmin_WorksAndKeepsTheSuppressions()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.DoNotContact);
        var phone = AddContactPoint(prospect.Id);
        AddSuppression(ContactPointTypeConstants.Phone, phone.Value);
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.ChangeStage(prospect.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.New });

        // Assert
        Assert.Equal(ProspectStageConstants.New, result.Stage);
        Assert.Equal(1, await context.Suppression.CountAsync());
    }

    [Fact]
    public async Task ChangeStage_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            _sut.ChangeStage(theirs.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.Engaged }));
    }

    [Fact]
    public async Task ChangeStage_Viewer_ThrowsForbidden()
    {
        // Arrange
        var own = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.ChangeStage(own.Id, new ChangeProspectStageModel { Stage = ProspectStageConstants.Engaged }));
    }

    // ------------------------------------------------------------------------------------------ reassign

    [Fact]
    public async Task Reassign_TeamLeadToATeammate_MovesTheProspect()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Reassign(prospect.Id, new ReassignProspectModel { OwnerUserId = RecruiterA2.Id });

        // Assert
        Assert.Equal(RecruiterA2.Id, result.OwnerUserId);
    }

    [Fact]
    public async Task Reassign_TeamLeadToAnotherTeam_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.Reassign(prospect.Id, new ReassignProspectModel { OwnerUserId = RecruiterB1.Id }));
        Assert.Equal(RecruiterA1.Id, (await context.Prospect.AsNoTracking().SingleAsync(x => x.Id == prospect.Id)).OwnerUserId);
    }

    [Fact]
    public async Task Reassign_AdminAcrossTeams_Works()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Reassign(prospect.Id, new ReassignProspectModel { OwnerUserId = RecruiterB1.Id });

        // Assert
        Assert.Equal(RecruiterB1.Id, result.OwnerUserId);
    }

    [Fact]
    public async Task Reassign_RecruiterGivingAwayTheirOwnProspect_ThrowsForbidden()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.Reassign(prospect.Id, new ReassignProspectModel { OwnerUserId = RecruiterA2.Id }));
    }

    [Fact]
    public async Task Reassign_TeamLeadForAnotherTeamsProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var prospect = AddProspect(RecruiterB1.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            _sut.Reassign(prospect.Id, new ReassignProspectModel { OwnerUserId = RecruiterA1.Id }));
    }

    [Fact]
    public async Task Reassign_ToAViewer_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.Reassign(prospect.Id, new ReassignProspectModel { OwnerUserId = Viewer.Id }));
    }

    // ------------------------------------------------------------------------------------------ contactability

    [Fact]
    public async Task GetContactability_ReportsEachChannelWithItsReason()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var phone = AddContactPoint(prospect.Id);
        AddConsent(phone, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.GetContactability(prospect.Id);

        // Assert
        Assert.Equal(prospect.Id, result.ProspectId);
        Assert.True(result.Sms.Allowed);
        Assert.False(result.Email.Allowed);
        Assert.Equal(ContactDecisionReasonConstants.NoContactPoint, result.Email.Reason);
    }

    [Fact]
    public async Task GetContactability_AnotherRecruitersProspect_ThrowsEntityNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetContactability(theirs.Id));
    }
}
