using System.Text.Json.Serialization;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Email;

// External wire models (standards.md section 22): our own classes, never IModel, never returned from a controller. Written
// from general knowledge of the Amazon SES v2 "SendEmail" operation and NOT checked against AWS's current documentation.

internal sealed class SesSendEmailRequest
{
    [JsonPropertyName("FromEmailAddress")]
    public string FromEmailAddress { get; set; } = string.Empty;

    [JsonPropertyName("Destination")]
    public SesDestination Destination { get; set; } = new();

    [JsonPropertyName("Content")]
    public SesContent Content { get; set; } = new();

    [JsonPropertyName("ConfigurationSetName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConfigurationSetName { get; set; }
}

internal sealed class SesDestination
{
    [JsonPropertyName("ToAddresses")]
    public List<string> ToAddresses { get; set; } = [];
}

internal sealed class SesContent
{
    [JsonPropertyName("Simple")]
    public SesSimpleMessage Simple { get; set; } = new();
}

internal sealed class SesSimpleMessage
{
    [JsonPropertyName("Subject")]
    public SesText Subject { get; set; } = new();

    [JsonPropertyName("Body")]
    public SesBody Body { get; set; } = new();

    /// <summary>Custom headers (the <c>List-Unsubscribe</c> pair). Whether SES v2's simple content accepts these is unverified.</summary>
    [JsonPropertyName("Headers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SesHeader>? Headers { get; set; }
}

internal sealed class SesBody
{
    [JsonPropertyName("Text")]
    public SesText Text { get; set; } = new();
}

internal sealed class SesText
{
    [JsonPropertyName("Data")]
    public string Data { get; set; } = string.Empty;

    [JsonPropertyName("Charset")]
    public string Charset { get; set; } = "UTF-8";
}

internal sealed class SesHeader
{
    [JsonPropertyName("Name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("Value")]
    public string Value { get; set; } = string.Empty;
}

internal sealed class SesSendEmailResponse
{
    [JsonPropertyName("MessageId")]
    public string? MessageId { get; set; }
}

internal sealed class SesErrorResponse
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("Message")]
    public string? MessageUpper { get; set; }

    [JsonPropertyName("__type")]
    public string? Type { get; set; }
}
