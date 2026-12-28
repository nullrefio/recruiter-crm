namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        // Restrict: message history is kept.
        builder.HasOne(e => e.Prospect)
            .WithMany(p => p.MessageList)
            .HasForeignKey(e => e.ProspectId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: message history is kept.
        builder.HasOne(e => e.ContactPoint)
            .WithMany(c => c.MessageList)
            .HasForeignKey(e => e.ContactPointId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: message history is kept.
        builder.HasOne(e => e.Enrollment)
            .WithMany(e => e.MessageList)
            .HasForeignKey(e => e.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: message history is kept.
        builder.HasOne(e => e.SequenceStep)
            .WithMany(s => s.MessageList)
            .HasForeignKey(e => e.SequenceStepId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique, so the attribute form would silently
        // build a non-unique index. A replayed webhook cannot create a second row for the same provider id (decision D8). PostgreSQL treats nulls as distinct, so messages without a provider id are unaffected.
        builder.HasIndex(e => new { e.ProviderName, e.ProviderMessageId }).IsUnique();
    }
}
