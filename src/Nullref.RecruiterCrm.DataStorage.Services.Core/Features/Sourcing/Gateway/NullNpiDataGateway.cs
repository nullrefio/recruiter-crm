namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;

/// <summary>
/// The do-nothing gateway: every search succeeds with no results. For tests and for hosts that deliberately have no NpiData.
/// </summary>
/// <remarks>
/// Deliberately <b>not</b> <c>[ScopedLifetime]</c>: <see cref="NpiDataGateway"/> owns the registration of
/// <see cref="INpiDataGateway"/>, and two registrations means the last one wins, silently (standards.md section 8). A test
/// or a host that wants this one passes it explicitly. Note this is different from an NpiData that is unconfigured:
/// the real gateway reports that as a failure with a message, so the UI says "not configured" rather than "no results".
/// </remarks>
public sealed class NullNpiDataGateway : INpiDataGateway
{
    public Task<NpiSearchOutcome> Search(NpiSearchCriteria criteria)
        => Task.FromResult(NpiSearchOutcome.Success([], 0, criteria?.PageNumber ?? 1, criteria?.PageSize ?? 25));

    public Task<NpiSearchOutcome> Find(IReadOnlyCollection<string> npis)
        => Task.FromResult(NpiSearchOutcome.Success([], 0, 1, 25));
}
