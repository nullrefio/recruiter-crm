namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class ContactPointConfiguration : IEntityTypeConfiguration<ContactPoint>
{
    public void Configure(EntityTypeBuilder<ContactPoint> builder)
    {
        // Restrict: contact history is kept; a prospect is closed out (DoNotContact), not deleted.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.ContactPointList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique, so the attribute form would silently
        // build a non-unique index. The same normalised value is stored once per prospect.
        builder.HasIndex(e => new { e.ProspectId, e.Type, e.Value }).IsUnique();
    }
}
