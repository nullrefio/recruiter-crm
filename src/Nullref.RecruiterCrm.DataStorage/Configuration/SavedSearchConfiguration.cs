namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class SavedSearchConfiguration : IEntityTypeConfiguration<SavedSearch>
{
    public void Configure(EntityTypeBuilder<SavedSearch> builder)
    {
        // Restrict: a seat with saved searches is deactivated, not deleted.
        builder.HasOne(e => e.OwnerUser)
            .WithMany(a => a.SavedSearchList)
            .HasForeignKey(e => e.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
