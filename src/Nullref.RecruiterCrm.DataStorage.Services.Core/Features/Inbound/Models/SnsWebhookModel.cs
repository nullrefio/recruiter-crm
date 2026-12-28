using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;

/// <summary>
/// What the SES-through-SNS webhook endpoint hands to the service: the request body, as received. SNS posts a JSON document with a
/// <c>text/plain</c> content type, so the controller reads the raw body rather than binding JSON. Our own model, not
/// the SNS wire model.
/// </summary>
public class SnsWebhookModel : AbstractValidatableModel, IModel
{
    /// <summary>The raw JSON body. Not trimmed: it is parsed as it came.</summary>
    [Required]
    [MaxLength(SnsMessageVerifier.MaxBodyLength)]
    public string Body { get; set; } = string.Empty;
}
