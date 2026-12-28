namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class SequenceStepConfiguration : IEntityTypeConfiguration<SequenceStep>
{
    public void Configure(EntityTypeBuilder<SequenceStep> builder)
    {
        // Restrict: steps are deleted explicitly by the service, after checking no enrolment is mid-sequence.
        builder.HasOne(e => e.Sequence)
            .WithMany(s => s.StepList)
            .HasForeignKey(e => e.SequenceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: a template in use by a step cannot be deleted; deactivate it.
        builder.HasOne(e => e.MessageTemplate)
            .WithMany(m => m.SequenceStepList)
            .HasForeignKey(e => e.MessageTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique, so the attribute form would silently
        // build a non-unique index. Step numbers are unique within a sequence.
        builder.HasIndex(e => new { e.SequenceId, e.StepNumber }).IsUnique();
    }
}
