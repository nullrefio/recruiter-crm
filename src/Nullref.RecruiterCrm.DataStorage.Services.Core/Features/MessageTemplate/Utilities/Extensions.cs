using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Utilities;

public static class Extensions
{
    public static MessageTemplateListModel ToListModel(this DbEntity.MessageTemplate item)
        => new()
        {
            MessageTemplateId = item.Id,
            Name = item.Name,
            Channel = item.Channel,
            Subject = item.Subject,
            BrandId = item.BrandId,
            IsActive = item.IsActive,
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
        };

    public static MessageTemplateModel ToModel(this DbEntity.MessageTemplate item)
        => new()
        {
            MessageTemplateId = item.Id,
            Name = item.Name,
            Channel = item.Channel,
            Subject = item.Subject,
            Body = item.Body,
            BrandId = item.BrandId,
            IsActive = item.IsActive,
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            MergeFieldNames = MergeFields.Analyze(item.Subject).Fields
                .Concat(MergeFields.Analyze(item.Body).Fields)
                .Distinct()
                .ToList(),
        };

    public static MergeFieldModel ToModel(this MergeFieldInfo item)
        => new()
        {
            Name = item.Name,
            Description = item.Description,
            Example = item.Example,
            Fallback = item.Fallback,
            EmailOnly = item.EmailOnly,
        };
}
