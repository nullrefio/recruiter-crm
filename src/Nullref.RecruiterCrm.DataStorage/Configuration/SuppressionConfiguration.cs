namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class SuppressionConfiguration : IEntityTypeConfiguration<Suppression>
{
    public void Configure(EntityTypeBuilder<Suppression> builder)
    {
        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique, so the attribute form would silently
        // build a non-unique index. One suppression per normalised value and type; adding one twice is a no-op.
        builder.HasIndex(e => new { e.Type, e.NormalizedValue }).IsUnique();
    }
}
