namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        // Restrict: consent evidence is never deleted with its prospect.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.ConsentRecordList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: consent evidence is never deleted with its contact point.
        builder.HasOne(e => e.ContactPoint)
            .WithMany(c => c.ConsentRecordList)
            .HasForeignKey(e => e.ContactPointId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
