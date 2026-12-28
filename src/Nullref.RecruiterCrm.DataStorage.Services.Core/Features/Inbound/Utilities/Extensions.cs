using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Utilities;

public static class Extensions
{
    /// <summary>The fixed sentence each outcome is reported with. No name, number or address is ever in it.</summary>
    public static string DefaultMessage(this WebhookOutcomeConstants outcome)
        => outcome switch
        {
            WebhookOutcomeConstants.Processed => "Processed.",
            WebhookOutcomeConstants.Duplicate => "Already processed; nothing changed.",
            WebhookOutcomeConstants.Unmatched => "No matching message or contact; nothing was created.",
            WebhookOutcomeConstants.Ignored => "Not an event this system acts on.",
            WebhookOutcomeConstants.Confirmed => "Subscription confirmed.",
            _ => "Unknown.",
        };

    public static WebhookResultModel ToModel(this WebhookOutcomeConstants outcome)
        => new() { Outcome = outcome, Message = outcome.DefaultMessage() };

    /// <summary>The form as the parser wants it: one value per field name (the first), after the signature has covered all of them.</summary>
    public static Dictionary<string, string> ToSingleValues(this TwilioWebhookModel model)
        => model.Form
            .Where(x => x.Value is { Length: > 0 } && x.Value[0] is not null)
            .ToDictionary(x => x.Key, x => x.Value[0], StringComparer.Ordinal);

    /// <summary>Every posted value as a name/value pair, which is what the signature is computed over.</summary>
    public static IEnumerable<KeyValuePair<string, string>> ToSignedPairs(this TwilioWebhookModel model)
        => model.Form.SelectMany(x => (x.Value ?? []).Select(v => new KeyValuePair<string, string>(x.Key, v ?? string.Empty)));

    /// <summary>The inbound message row for a verified provider event, unsaved. <paramref name="enrollmentId"/> links it to the sequence that last wrote to this contact point, when there is one.</summary>
    public static DbEntity.Message ToMessage(this InboundMessageEvent inbound, DbEntity.ContactPoint point, Guid? enrollmentId, DateTime now)
        => new()
        {
            ProspectId = point.ProspectId,
            ContactPointId = point.Id,
            EnrollmentId = enrollmentId,
            Channel = inbound.Channel,
            Direction = DirectionConstants.Inbound,
            Status = MessageStatusConstants.Received,
            FromAddress = Cut(inbound.From, DbEntity.Message.MaxLengthValues.FromAddress)!,
            ToAddress = Cut(string.IsNullOrWhiteSpace(inbound.To) ? "(unknown)" : inbound.To, DbEntity.Message.MaxLengthValues.ToAddress)!,
            Subject = Cut(inbound.Subject, DbEntity.Message.MaxLengthValues.Subject),
            Body = string.IsNullOrWhiteSpace(inbound.Body) ? "(empty)" : inbound.Body,
            ProviderName = Cut(inbound.ProviderName, DbEntity.Message.MaxLengthValues.ProviderName),
            ProviderMessageId = Cut(inbound.ProviderMessageId, DbEntity.Message.MaxLengthValues.ProviderMessageId),
            ReceivedTimestamp = now,
        };

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}
