using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Utilities;

public static class Extensions
{
    /// <summary>True while the record permits contact: granted and not withdrawn.</summary>
    public static bool PermitsContact(this DbEntity.ConsentRecord item)
        => item.Status == ConsentStatusConstants.Granted && item.WithdrawnTimestamp is null;

    public static ConsentModel ToModel(this DbEntity.ConsentRecord item)
        => new()
        {
            ConsentId = item.Id,
            ProspectId = item.ProspectId,
            ContactPointId = item.ContactPointId,
            Channel = item.Channel,
            Status = item.Status,
            Method = item.Method,
            WordingShown = item.WordingShown,
            EvidenceReference = item.EvidenceReference,
            ConsentTimestamp = item.ConsentTimestamp.ToLocalDateTime(),
            WithdrawnTimestamp = item.WithdrawnTimestamp?.ToLocalDateTime(),
            WithdrawnReason = item.WithdrawnReason,
            CapturedByUserId = item.CapturedByUserId,
            IsActive = item.PermitsContact(),
        };
}
