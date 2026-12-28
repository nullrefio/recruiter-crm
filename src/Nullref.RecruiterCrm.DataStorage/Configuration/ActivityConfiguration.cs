namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        // Restrict: the contact log is a historical fact and is kept.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.ActivityList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: historical fact.
        builder.HasOne(e => e.Message)
            .WithMany(m => m.ActivityList)
            .HasForeignKey(e => e.MessageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
