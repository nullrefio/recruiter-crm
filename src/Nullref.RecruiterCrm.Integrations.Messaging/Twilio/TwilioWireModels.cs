using System.Text.Json.Serialization;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Twilio;

// External wire models (standards.md section 22): our own classes, never IModel, never returned from a controller. Written
// from general knowledge of Twilio's Messages resource and NOT checked against Twilio's current documentation.

/// <summary>The part of Twilio's "create message" 2xx response this system reads.</summary>
internal sealed class TwilioMessageResponse
{
    [JsonPropertyName("sid")]
    public string? Sid { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("error_code")]
    public int? ErrorCode { get; set; }

    [JsonPropertyName("error_message")]
    public string? ErrorMessage { get; set; }
}

/// <summary>Twilio's error body for a 4xx or 5xx response.</summary>
internal sealed class TwilioErrorResponse
{
    [JsonPropertyName("code")]
    public int? Code { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("status")]
    public int? Status { get; set; }
}
