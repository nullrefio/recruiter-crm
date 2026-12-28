using System.Text.RegularExpressions;

namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// How the seeder writes the body of a message that the real pipeline "sent". It mirrors <c>MessageComposer</c> in Services.Core
/// (MockData may not reference that project), and a Services.Core test composes the same inputs through both and compares them, so a
/// change to the real composer that this copy does not follow fails a test rather than quietly aging the demo data.
/// </summary>
public static class MockMessageText
{
    public const string SmsOptOutLine = "Reply STOP to opt out.";

    public const string FallbackSubject = "A message for you";

    private static readonly Regex StopWord = new(@"\bSTOP\b", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string ComposeSms(string bodyTemplate, IReadOnlyDictionary<string, string?> values)
    {
        var body = MergeFields.Render(bodyTemplate, values).Trim();
        return StopWord.IsMatch(body) ? body : $"{body}\n{SmsOptOutLine}".Trim();
    }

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
