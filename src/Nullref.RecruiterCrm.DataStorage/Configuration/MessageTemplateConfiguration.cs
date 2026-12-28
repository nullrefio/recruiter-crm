namespace Nullref.RecruiterCrm.DataStorage.Configuration;

internal class MessageTemplateConfiguration : IEntityTypeConfiguration<MessageTemplate>
{
    public void Configure(EntityTypeBuilder<MessageTemplate> builder)
    {
        // Restrict: a brand with templates cannot be deleted; deactivate it instead.
        builder.HasOne(e => e.Brand)
            .WithMany(b => b.MessageTemplateList)
            .HasForeignKey(e => e.BrandId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
