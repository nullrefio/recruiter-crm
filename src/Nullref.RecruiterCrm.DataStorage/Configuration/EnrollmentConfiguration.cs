namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        // Restrict: enrolment history is kept.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.EnrollmentList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: a sequence with enrolments cannot be deleted; deactivate it.
        builder.HasOne(e => e.Sequence)
            .WithMany(s => s.EnrollmentList)
            .HasForeignKey(e => e.SequenceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Partial unique index (standards section 3 exception a): a prospect has at most one Active enrolment per sequence, while Completed/Stopped rows may repeat. 1 is EnrollmentStatusConstants.Active.
        builder.HasIndex(e => new { e.ProspectId, e.SequenceId })
            .IsUnique()
            .HasFilter("status = 1");
    }
}
