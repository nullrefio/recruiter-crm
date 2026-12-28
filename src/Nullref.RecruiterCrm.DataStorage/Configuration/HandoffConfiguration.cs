namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class HandoffConfiguration : IEntityTypeConfiguration<Handoff>
{
    public void Configure(EntityTypeBuilder<Handoff> builder)
    {
        // Restrict: the hand-off record is kept.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.HandoffList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
