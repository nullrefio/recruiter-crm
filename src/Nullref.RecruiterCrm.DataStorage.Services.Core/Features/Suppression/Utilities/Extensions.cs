using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Utilities;

public static class Extensions
{
    public static SuppressionModel ToModel(this DbEntity.Suppression item)
        => new()
        {
            SuppressionId = item.Id,
            Type = item.Type,
            NormalizedValue = item.NormalizedValue,
            Reason = item.Reason,
            Detail = item.Detail,
            ProspectId = item.ProspectId,
            AddedByUserId = item.AddedByUserId,
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
        };
}
