namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class ProspectConfiguration : IEntityTypeConfiguration<Prospect>
{
    public void Configure(EntityTypeBuilder<Prospect> builder)
    {
        // Restrict: a brand with prospects cannot be deleted; deactivate it instead.
        builder.HasOne(e => e.Brand)
            .WithMany(b => b.ProspectList)
            .HasForeignKey(e => e.BrandId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: a seat that owns prospects is deactivated, not deleted; reassign first.
        builder.HasOne(e => e.OwnerUser)
            .WithMany(a => a.OwnedProspectList)
            .HasForeignKey(e => e.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
