namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class FollowUpTaskConfiguration : IEntityTypeConfiguration<FollowUpTask>
{
    public void Configure(EntityTypeBuilder<FollowUpTask> builder)
    {
        // Restrict: task history is kept.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.FollowUpTaskList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: a seat with tasks is deactivated, not deleted; reassign first.
        builder.HasOne(e => e.AssignedUser)
            .WithMany(a => a.AssignedFollowUpTaskList)
            .HasForeignKey(e => e.AssignedUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
