namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Database-wide names that more than one layer needs to agree on.
/// </summary>
public static class DatabaseConstantValues
{
    /// <summary>
    /// The case- and accent-insensitive ICU collation every string column uses (see
    /// <c>DataContext.OnModelCreating</c>). A raw <c>Contains</c>/<c>LIKE</c> against a column with
    /// this collation throws <c>0A000</c> on PostgreSQL — search through <c>ApplySearch()</c> or
    /// <c>WhereContainsCi</c> instead.
    /// </summary>
    public const string CollationName = "ci_collation";
}
