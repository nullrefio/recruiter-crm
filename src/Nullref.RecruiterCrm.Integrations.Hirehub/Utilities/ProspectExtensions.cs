namespace Nullref.RecruiterCrm.Integrations.Hirehub.Utilities;

/// <summary>
/// <c>Prospect</c> to HireHub's candidate. HireHub's person is a name, an email and a phone number, and the email is required, which is
/// why a prospect with no personal email address cannot be handed off.
/// </summary>
public static class ProspectExtensions
{
    public const int MaxName = 100;
    public const int MaxEmail = 300;
    public const int MaxPhone = 40;

    /// <summary>
    /// The address a prospect is handed off with: an active <b>personal</b> email (never a practice address, which is a desk's, not
    /// the person's), primary first, then the oldest. Null when there is none.
    /// </summary>
    public static DbEntity.ContactPoint? HandoffEmail(this IEnumerable<DbEntity.ContactPoint> points)
        => Pick(points, ContactPointTypeConstants.Email);

    /// <summary>The active personal phone number, primary first. A practice line is never sent as a candidate's phone.</summary>
    public static DbEntity.ContactPoint? HandoffPhone(this IEnumerable<DbEntity.ContactPoint> points)
        => Pick(points, ContactPointTypeConstants.Phone);

    private static DbEntity.ContactPoint? Pick(IEnumerable<DbEntity.ContactPoint> points, ContactPointTypeConstants type)
        => points
            .Where(x => x.Type == type && x.Kind == ContactPointKindConstants.Personal && x.IsActive && !string.IsNullOrWhiteSpace(x.Value))
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.CreatedTimestamp)
            .FirstOrDefault();

    /// <summary>
    /// The prospect as a candidate, or null when it cannot be sent (no personal email, no name). <paramref name="prospect"/> must have
    /// its <c>ContactPointList</c> loaded.
    /// </summary>
    public static HirehubCandidate? ToHirehubCandidate(this DbEntity.Prospect prospect, Guid handoffId)
    {
        var email = prospect.ContactPointList.HandoffEmail();
        var phone = prospect.ContactPointList.HandoffPhone();
        var firstName = HirehubText.Clip(prospect.FirstName, MaxName);
        var lastName = HirehubText.Clip(prospect.LastName, MaxName);
        var address = HirehubText.Clip(email?.Value, MaxEmail);
        if (address is null || firstName is null || lastName is null) return null;

        return new HirehubCandidate
        {
            HandoffId = handoffId,
            ProspectId = prospect.Id,
            ExternalId = HirehubExternalId.For(prospect.Id),
            FirstName = firstName,
            LastName = lastName,
            Email = address,
            Phone = HirehubText.Clip(phone?.Value, MaxPhone),
            SourceUpdated = prospect.SourceUpdated(),
        };
    }

    /// <summary>
    /// The latest change to anything that is sent: the prospect, or the email or phone used. A new email therefore makes a newer
    /// payload that HireHub will take, while an unchanged prospect repeats an identical one that HireHub ignores.
    /// </summary>
    public static DateTime SourceUpdated(this DbEntity.Prospect prospect)
    {
        var times = new List<DateTime> { prospect.CreatedTimestamp, prospect.ModifiedTimestamp };
        foreach (var point in new[] { prospect.ContactPointList.HandoffEmail(), prospect.ContactPointList.HandoffPhone() })
        {
            if (point is null) continue;
            times.Add(point.CreatedTimestamp);
            times.Add(point.ModifiedTimestamp);
        }

        return HirehubText.Latest(times.ToArray());
    }

    /// <summary>The wire item for HireHub's <c>POST /candidates:batch</c>.</summary>
    public static BatchIntegrationCandidateItemModel ToHirehubModel(this HirehubCandidate candidate) => new()
    {
        ExternalId = candidate.ExternalId,
        FirstName = candidate.FirstName,
        LastName = candidate.LastName,
        Email = candidate.Email,
        Phone = candidate.Phone,
        SourceUpdatedAt = HirehubText.ToUtc(candidate.SourceUpdated),
    };
}
