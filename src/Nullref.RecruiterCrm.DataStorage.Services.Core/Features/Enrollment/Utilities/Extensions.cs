using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Utilities;

public static class Extensions
{
    /// <summary>The one include list for an enrolment read: the prospect and the sequence, for the names.</summary>
    public static IQueryable<DbEntity.Enrollment> WithEnrollmentIncludes(this IQueryable<DbEntity.Enrollment> query)
        => query.Include(x => x.Prospect).Include(x => x.Sequence);

    /// <summary>Whether the enrolment is still running (active or paused), as opposed to ended.</summary>
    public static bool IsLive(this DbEntity.Enrollment item)
        => item.Status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused;

    public static EnrollmentModel ToModel(this DbEntity.Enrollment item, int stepCount)
        => new()
        {
            EnrollmentId = item.Id,
            ProspectId = item.ProspectId,
            ProspectName = item.Prospect is { } p ? $"{p.FirstName} {p.LastName}".Trim() : string.Empty,
            SequenceId = item.SequenceId,
            SequenceName = item.Sequence?.Name ?? string.Empty,
            Status = item.Status,
            CurrentStepNumber = item.CurrentStepNumber,
            StepCount = stepCount,
            NextSendTimestamp = item.NextSendTimestamp?.ToLocalDateTime(),
            EnrolledTimestamp = item.EnrolledTimestamp.ToLocalDateTime(),
            EnrolledByUserId = item.EnrolledByUserId,
            CompletedTimestamp = item.CompletedTimestamp?.ToLocalDateTime(),
            StoppedReason = item.StoppedReason,
        };
}
