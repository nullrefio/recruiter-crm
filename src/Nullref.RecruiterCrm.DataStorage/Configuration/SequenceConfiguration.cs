namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class SequenceConfiguration : IEntityTypeConfiguration<Sequence>
{
    public void Configure(EntityTypeBuilder<Sequence> builder)
    {
        // Restrict: a seat that owns sequences is deactivated, not deleted; reassign first.
        builder.HasOne(e => e.OwnerUser)
            .WithMany(a => a.OwnedSequenceList)
            .HasForeignKey(e => e.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
