using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;

/// <summary>The caller's own open follow-ups, counted for the "today" page.</summary>
[ReadOnly(true)]
public class FollowUpSummaryModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Open { get; internal set; }

    [Required]
    public int DueToday { get; internal set; }

    [Required]
    public int Overdue { get; internal set; }
}
