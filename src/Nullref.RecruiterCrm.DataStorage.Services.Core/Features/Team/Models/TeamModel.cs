using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Models;

/// <summary>A team, for display and for a team filter.</summary>
[ReadOnly(true)]
public class TeamModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid TeamId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Team.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    public Guid? LeadUserId { get; internal set; }

    /// <summary>The team lead's name; null when the team has no lead or the lead's row is gone.</summary>
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string? LeadName { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>Active users on the team.</summary>
    [Required]
    public int MemberCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
