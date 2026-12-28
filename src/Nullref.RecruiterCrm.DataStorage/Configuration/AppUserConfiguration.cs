namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        // Restrict: a team with seats cannot be deleted; deactivate it instead.
        builder.HasOne(e => e.Team)
            .WithMany(t => t.AppUserList)
            .HasForeignKey(e => e.TeamId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
