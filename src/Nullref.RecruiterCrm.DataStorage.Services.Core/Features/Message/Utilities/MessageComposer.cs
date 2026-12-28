using System.Text.RegularExpressions;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;

/// <summary>
/// Turns a template and a prospect's merge values into the text that is actually sent, adding what the law and the carriers
/// expect (decisions D4 and D5). Pure: no database, no clock, no settings.
/// </summary>
/// <remarks>
/// <para>
/// <b>Text messages</b> always end with an opt-out line (<see cref="SmsOptOutLine"/>) unless the template already says
/// "STOP" as a word. The inbound STOP handling is step 10's.
/// </para>
/// <para>
/// <b>Email</b> always carries the sender's postal address and an unsubscribe link: the template may place them with
/// <c>{{postal_address}}</c> and <c>{{unsubscribe_url}}</c>, and whichever the finished body does not already contain is
/// added in a footer. There is no way to compose an email without both. Email is plain text only.
/// </para>
/// </remarks>
public static class MessageComposer
{
    /// <summary>Twilio's ceiling for one message body, which is also the longest text this system will send.</summary>
    public const int MaxSmsLength = 1600;

    public const string SmsOptOutLine = "Reply STOP to opt out.";

    /// <summary>Used when a rendered email subject comes out blank.</summary>
    public const string FallbackSubject = "A message for you";

    private static readonly Regex StopWord = new(@"\bSTOP\b", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Merges the body and adds the opt-out line when it is missing.</summary>
    public static string ComposeSms(string bodyTemplate, IReadOnlyDictionary<string, string?> values)
    {
        var body = MergeFields.Render(bodyTemplate, values).Trim();
        return StopWord.IsMatch(body) ? body : $"{body}\n{SmsOptOutLine}".Trim();
    }

    /// <summary>Merges the subject and body and adds the footer (postal address, unsubscribe link) that the body lacks.</summary>
    /// <param name="values">The merge values; the caller has already put <c>unsubscribe_url</c> and <c>postal_address</c> in.</param>
    public static (string Subject, string Body) ComposeEmail(
        string? subjectTemplate,
        string bodyTemplate,
        IReadOnlyDictionary<string, string?> values,
        string unsubscribeUrl,
        string postalAddress)
    {
        var subject = MergeFields.RenderSingleLine(subjectTemplate, values);
        if (subject.Length == 0)
            subject = FallbackSubject;

        var body = MergeFields.Render(bodyTemplate, values).TrimEnd();

        var footer = new List<string>();
        if (!body.Contains(postalAddress, StringComparison.OrdinalIgnoreCase))
            footer.Add(postalAddress);
        if (!body.Contains(unsubscribeUrl, StringComparison.Ordinal))
            footer.Add($"To stop receiving emails from us, unsubscribe here: {unsubscribeUrl}");

        if (footer.Count > 0)
            body = $"{body}\n\n--\n{string.Join('\n', footer)}";

        return (subject, body);
    }
}
