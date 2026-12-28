using System.Text;
using System.Text.RegularExpressions;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>One merge field a template may use, as <c>{{name}}</c>.</summary>
/// <param name="Name">Lower-case snake case, without braces.</param>
/// <param name="Description">What it is replaced with, for the template editor.</param>
/// <param name="Example">A sample value for the editor's preview.</param>
/// <param name="Fallback">What it becomes when the prospect has no value for it, so a message never says "Hi , ".</param>
/// <param name="EmailOnly">True for the fields only an email can carry (the unsubscribe link and the postal address).</param>
public sealed record MergeFieldInfo(string Name, string Description, string Example, string Fallback, bool EmailOnly);

/// <summary>What <see cref="MergeFields.Analyze"/> found in a piece of template text.</summary>
/// <param name="Fields">The distinct known field names used, lower-cased.</param>
/// <param name="Unknown">The distinct names used that are not merge fields, lower-cased.</param>
/// <param name="HasStrayBraces">True when a <c>{{</c> or <c>}}</c> is left that is not part of a well-formed <c>{{name}}</c>.</param>
public sealed record MergeFieldAnalysis(IReadOnlyList<string> Fields, IReadOnlyList<string> Unknown, bool HasStrayBraces);

/// <summary>
/// The template merge-field language: <c>{{first_name}}</c> style tokens, a fixed list of known names, and a
/// renderer. A template is checked when it is saved, so a stored template always renders; an unknown field is rejected
/// then, not discovered when the thousandth message goes out.
/// </summary>
/// <remarks>
/// <para>
/// <b>Syntax.</b> Two braces, a name of letters, digits and underscores (spaces inside the braces are ignored), two braces.
/// Names are case-insensitive. There are no expressions, conditionals or loops: a template is text with holes.
/// Anything else containing <c>{{</c> or <c>}}</c> is a mistake and is rejected as stray braces.
/// </para>
/// <para>
/// <b>Values are data, not template.</b> The renderer makes one pass, so a value that itself contains <c>{{x}}</c> is
/// inserted as written and never expanded. Control characters in a value (a name pasted with a line break) become spaces, so
/// a value can never add a line to an email subject or break an SMS apart.
/// </para>
/// <para>
/// <b>A missing value never fails a send.</b> It becomes the field's fallback ("there" for a first name, "your area" for a
/// city). The fields the sender fills itself (<c>unsubscribe_url</c>, <c>postal_address</c>) are email only.
/// </para>
/// </remarks>
public static class MergeFields
{
    /// <summary>The fields a template may use.</summary>
    public static IReadOnlyList<MergeFieldInfo> All { get; } =
    [
        new("first_name", "The prospect's first name.", "Alex", "there", false),
        new("last_name", "The prospect's last name.", "Rivera", string.Empty, false),
        new("full_name", "The prospect's first and last name.", "Alex Rivera", "there", false),
        new("profession", "The prospect's profession.", "Physician", "clinician", false),
        new("specialty", "The prospect's specialty.", "Family Medicine", "your specialty", false),
        new("city", "The prospect's city.", "Atlanta", "your area", false),
        new("state", "The prospect's two-letter state.", "GA", "your state", false),
        new("recruiter_name", "The name of the recruiter who owns the prospect.", "Jordan Lee", "your recruiter", false),
        new("brand_name", "The name of the prospect's brand.", "Demo Physician Search", "our team", false),
        new("unsubscribe_url", "The one-click unsubscribe link. Every email carries one whether or not the template uses this field.", "https://crm.example.com/unsubscribe/abc123", string.Empty, true),
        new("postal_address", "The sender's postal address. Every email carries one whether or not the template uses this field.", "100 Main Street, Atlanta, GA 30301", string.Empty, true),
    ];

    private static readonly Dictionary<string, MergeFieldInfo> ByName =
        All.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

    private static readonly Regex Token = new(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The info for a field name, or null when it is not a merge field.</summary>
    public static MergeFieldInfo? Find(string name)
        => ByName.GetValueOrDefault(name);

    /// <summary>Which fields the text uses, which names are unknown, and whether there are stray braces. Null or empty text uses none.</summary>
    public static MergeFieldAnalysis Analyze(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return new MergeFieldAnalysis([], [], false);

        var known = new List<string>();
        var unknown = new List<string>();
        foreach (Match match in Token.Matches(text))
        {
            var name = match.Groups[1].Value.ToLowerInvariant();
            var bucket = ByName.ContainsKey(name) ? known : unknown;
            if (!bucket.Contains(name))
                bucket.Add(name);
        }

        var leftover = Token.Replace(text, string.Empty);
        var stray = leftover.Contains("{{", StringComparison.Ordinal) || leftover.Contains("}}", StringComparison.Ordinal);

        return new MergeFieldAnalysis(known, unknown, stray);
    }

    /// <summary>
    /// The things wrong with a piece of template text for a channel, as sentences for a person; empty when it is fine.
    /// </summary>
    /// <param name="text">The subject or body.</param>
    /// <param name="channel">The channel the template is for. Email-only fields are refused in a text message.</param>
    /// <param name="label">What the text is called in a message, such as "The body".</param>
    public static IReadOnlyList<string> Problems(string? text, ChannelConstants channel, string label)
    {
        var analysis = Analyze(text);
        var problems = new List<string>();

        if (analysis.HasStrayBraces)
            problems.Add($"{label} has a stray \"{{{{\" or \"}}}}\". A merge field is written like {{{{first_name}}}}.");

        if (analysis.Unknown.Count > 0)
            problems.Add($"{label} uses unknown merge fields: {string.Join(", ", analysis.Unknown.Select(x => "{{" + x + "}}"))}.");

        if (channel == ChannelConstants.Sms)
        {
            var emailOnly = analysis.Fields.Where(x => ByName[x].EmailOnly).ToList();
            if (emailOnly.Count > 0)
                problems.Add($"{label} uses merge fields that only an email can carry: {string.Join(", ", emailOnly.Select(x => "{{" + x + "}}"))}.");
        }

        return problems;
    }

    /// <summary>
    /// Replaces every known field with its value, or its fallback when the value is missing or blank. Text that is not a
    /// field is left exactly as written. An unknown field (which a saved template cannot have) becomes empty.
    /// </summary>
    /// <param name="text">The template text.</param>
    /// <param name="values">Field name to value; names are matched case-insensitively.</param>
    public static string Render(string? text, IReadOnlyDictionary<string, string?> values)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        return Token.Replace(text, match =>
        {
            var name = match.Groups[1].Value;
            if (!ByName.TryGetValue(name, out var info))
                return string.Empty;

            var value = Lookup(values, info.Name);
            var clean = value is null ? string.Empty : Clean(value);
            return clean.Length == 0 ? info.Fallback : clean;
        });
    }

    /// <summary>
    /// <see cref="Render"/> for a one-line field such as an email subject: any run of white space, line breaks included,
    /// becomes a single space, so a subject can never carry a header-injection line.
    /// </summary>
    public static string RenderSingleLine(string? text, IReadOnlyDictionary<string, string?> values)
        => Regex.Replace(Render(text, values), @"\s+", " ").Trim();

    private static string? Lookup(IReadOnlyDictionary<string, string?> values, string name)
    {
        if (values.TryGetValue(name, out var exact))
            return exact;

        foreach (var pair in values)
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
                return pair.Value;

        return null;
    }

    private static string Clean(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
            builder.Append(char.IsControl(c) ? ' ' : c);

        return builder.ToString().Trim();
    }
}
