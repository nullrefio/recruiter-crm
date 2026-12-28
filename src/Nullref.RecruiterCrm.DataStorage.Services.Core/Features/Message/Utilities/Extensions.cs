using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;

public static class Extensions
{
    /// <summary>The include list for an outbox read: the prospect, for the name.</summary>
    public static IQueryable<DbEntity.Message> WithMessageIncludes(this IQueryable<DbEntity.Message> query)
        => query.Include(x => x.Prospect);

    public static MessageModel ToModel(this DbEntity.Message item)
        => new()
        {
            MessageId = item.Id,
            ProspectId = item.ProspectId,
            ProspectName = item.Prospect is { } p ? $"{p.FirstName} {p.LastName}".Trim() : string.Empty,
            ContactPointId = item.ContactPointId,
            EnrollmentId = item.EnrollmentId,
            SequenceStepId = item.SequenceStepId,
            Channel = item.Channel,
            Direction = item.Direction,
            Status = item.Status,
            FromAddress = item.FromAddress,
            ToAddress = item.ToAddress,
            Subject = item.Subject,
            Body = item.Body,
            ProviderName = item.ProviderName,
            ProviderMessageId = item.ProviderMessageId,
            ErrorCode = item.ErrorCode,
            ErrorMessage = item.ErrorMessage,
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            SentTimestamp = item.SentTimestamp?.ToLocalDateTime(),
            DeliveredTimestamp = item.DeliveredTimestamp?.ToLocalDateTime(),
            ReceivedTimestamp = item.ReceivedTimestamp?.ToLocalDateTime(),
        };
}
