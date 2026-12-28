using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Authorization.Services;

/// <summary>Pure tests of the role-to-permission table. No database, so no <see cref="TestBase"/>.</summary>
public class RolePermissionsTests
{
    private static readonly PermissionConstants[] WritePermissions =
    [
        PermissionConstants.EditProspects,
        PermissionConstants.SourceProspects,
        PermissionConstants.HandOffProspects,
        PermissionConstants.ManageConsent,
        PermissionConstants.ManageSuppression,
        PermissionConstants.LogActivity,
        PermissionConstants.ManageFollowUps,
        PermissionConstants.ManageTemplates,
        PermissionConstants.ManageSequences,
        PermissionConstants.EnrollProspects,
        PermissionConstants.SendMessages,
        PermissionConstants.ManageUsers,
        PermissionConstants.ManageTeams,
        PermissionConstants.ManageSettings,
    ];

    [Fact]
    public void For_Admin_HoldsEveryDefinedPermission()
    {
        // Arrange
        var all = Enum.GetValues<PermissionConstants>().Where(x => x != PermissionConstants.Unknown).ToList();

        // Act
        var held = RolePermissions.For(UserRoleConstants.Admin);

        // Assert
        Assert.NotEmpty(all);
        Assert.Equal(all.OrderBy(x => (int)x), held.OrderBy(x => (int)x));
    }

    [Fact]
    public void For_Recruiter_HoldsOwnScopeOnlyAndNoTeamOrAdminPermissions()
    {
        // Act
        var held = RolePermissions.For(UserRoleConstants.Recruiter);

        // Assert
        Assert.Contains(PermissionConstants.ViewOwnProspects, held);
        Assert.Contains(PermissionConstants.ManageConsent, held);
        Assert.Contains(PermissionConstants.HandOffProspects, held);
        Assert.DoesNotContain(PermissionConstants.ViewTeamProspects, held);
        Assert.DoesNotContain(PermissionConstants.ViewAllProspects, held);
        Assert.DoesNotContain(PermissionConstants.ManageSequences, held);
        Assert.DoesNotContain(PermissionConstants.ManageTemplates, held);
        Assert.DoesNotContain(PermissionConstants.ViewOutbox, held);
        Assert.DoesNotContain(PermissionConstants.ManageSuppression, held);
        Assert.DoesNotContain(PermissionConstants.ManageUsers, held);
    }

    [Fact]
    public void For_TeamLead_AddsTeamScopeSequencesTemplatesAndOutboxToTheRecruiterSet()
    {
        // Act
        var held = RolePermissions.For(UserRoleConstants.TeamLead);

        // Assert
        Assert.All(RolePermissions.For(UserRoleConstants.Recruiter), p => Assert.Contains(p, held));
        Assert.Contains(PermissionConstants.ViewTeamProspects, held);
        Assert.Contains(PermissionConstants.ManageSequences, held);
        Assert.Contains(PermissionConstants.ManageTemplates, held);
        Assert.Contains(PermissionConstants.ViewOutbox, held);
        Assert.DoesNotContain(PermissionConstants.ViewAllProspects, held);
        Assert.DoesNotContain(PermissionConstants.ManageUsers, held);
        Assert.DoesNotContain(PermissionConstants.SendMessages, held);
    }

    [Fact]
    public void For_Viewer_HoldsNoWritePermissionAndCanStillRead()
    {
        // Act
        var held = RolePermissions.For(UserRoleConstants.Viewer);

        // Assert
        Assert.NotEmpty(held);
        Assert.Contains(PermissionConstants.ViewOwnProspects, held);
        Assert.All(WritePermissions, p => Assert.DoesNotContain(p, held));
    }

    [Fact]
    public void For_Unknown_HoldsNothing()
    {
        // Act / Assert
        Assert.Empty(RolePermissions.For(UserRoleConstants.Unknown));
        Assert.Empty(RolePermissions.For((UserRoleConstants)999));
    }

    [Fact]
    public void EveryDefinedPermission_HasACategoryOtherThanOther()
    {
        // Arrange
        var all = Enum.GetValues<PermissionConstants>().Where(x => x != PermissionConstants.Unknown).ToList();

        // Act / Assert
        Assert.NotEmpty(all);
        Assert.All(all, p => Assert.NotEqual(PermissionCategories.Other, PermissionCategories.GetCategoryForPermission(p)));
    }
}
