using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Utilities;

public static class Extensions
{
    public static ContactPointModel ToModel(this DbEntity.ContactPoint item, bool isSuppressed)
        => new()
        {
            ContactPointId = item.Id,
            ProspectId = item.ProspectId,
            Type = item.Type,
            Kind = item.Kind,
            Value = item.Value,
            EnteredValue = item.EnteredValue,
            Source = item.Source,
            IsVerified = item.IsVerified,
            VerifiedTimestamp = item.VerifiedTimestamp?.ToLocalDateTime(),
            IsPrimary = item.IsPrimary,
            IsActive = item.IsActive,
            IsSuppressed = isSuppressed,
        };
}
