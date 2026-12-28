namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;

/// <summary>
/// What the Twilio webhook endpoints hand to the service: the <c>X-Twilio-Signature</c> header and the posted form fields, exactly
/// as received. <b>This is our own model, not Twilio's wire model</b> (standards.md section 22): the vendor's field names are read
/// inside the service, after the signature has been verified, and never cross the controller.
/// </summary>
/// <remarks>
/// The controller builds it from the request: <c>Signature</c> from the header, <c>Form</c> from <c>Request.Form</c>
/// with every value kept (<c>Form[name] = values</c>), because the signature covers the form as posted. The URL is deliberately
/// not part of the model: it is read from settings (<c>Messaging:Twilio:InboundUrl</c> / <c>StatusCallbackUrl</c>), never from the
/// request, so a spoofed <c>Host</c> header cannot change what is verified.
/// </remarks>
public class TwilioWebhookModel : AbstractValidatableModel, IModel
{
    public const int MaxSignatureLength = 200;
    public const int MaxFields = 100;
    public const int MaxFieldNameLength = 100;
    public const int MaxFieldValueLength = 10_000;

    /// <summary>
    /// The <c>X-Twilio-Signature</c> header value; empty when the header was missing. Not <c>[Required]</c> on purpose: a missing signature must be
    /// answered like a wrong one (403 from the signature check), not as a validation error (422) that says which part was missing.
    /// </summary>
    [AutoTrim]
    [MaxLength(MaxSignatureLength)]
    public string Signature { get; set; } = string.Empty;

    /// <summary>The posted form: field name to its value(s). Not trimmed or changed: the signature covers it exactly as posted.</summary>
    public Dictionary<string, string[]> Form { get; set; } = [];

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Form.Count > MaxFields)
            yield return new ValidationResult($"A webhook form has at most {MaxFields} fields.", [nameof(Form)]);

        if (Form.Any(x => x.Key.Length > MaxFieldNameLength || (x.Value ?? []).Any(v => (v ?? string.Empty).Length > MaxFieldValueLength)))
            yield return new ValidationResult("A webhook form field is too long.", [nameof(Form)]);
    }
}
