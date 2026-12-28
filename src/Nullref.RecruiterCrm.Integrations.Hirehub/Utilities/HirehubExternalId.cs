namespace Nullref.RecruiterCrm.Integrations.Hirehub.Utilities;

/// <summary>
/// The id HireHub knows a candidate by: the prospect's own <c>Id</c>. HireHub scopes an external id to the integration client and the
/// kind of record, so no prefix is needed. Stable, unique, and within HireHub's rule of 1 to 100 characters from <c>A-Z a-z 0-9 . _ : -</c>.
/// </summary>
public static class HirehubExternalId
{
    public static string For(Guid id) => id.ToString("D");
}
