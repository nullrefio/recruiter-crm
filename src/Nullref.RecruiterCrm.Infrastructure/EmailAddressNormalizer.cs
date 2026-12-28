namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// Normalises an email address to the form stored in <c>contact_point.value</c> and <c>suppression.normalized_value</c>:
/// trimmed and lower-case. Matching a suppression, an unsubscribe or an inbound message is exact string equality on this
/// form, so both sides must go through here.
/// </summary>
/// <remarks>
/// This is a plausibility check, not RFC 5322: one <c>@</c>, a non-empty local part, a domain with a dot and no label that
/// is empty, no whitespace or angle brackets (so a pasted "Name &lt;a@b.com&gt;" is refused, not stored).
/// Whether the mailbox exists is something only sending can tell.
/// </remarks>
public static class EmailAddressNormalizer
{
    /// <summary>The longest address SMTP allows, and the column size.</summary>
    public const int MaxLength = 254;

    /// <summary>The normalised address, or null when <paramref name="input"/> is not plausibly an email address.</summary>
    public static string? Normalize(string? input)
        => TryNormalize(input, out var normalized) ? normalized : null;

    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
            return false;

        var value = input.Trim().ToLowerInvariant();
        if (value.Length > MaxLength)
            return false;

        if (value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '<' or '>' or ',' or ';' or '(' or ')'))
            return false;

        var at = value.IndexOf('@');
        if (at <= 0 || at != value.LastIndexOf('@') || at == value.Length - 1)
            return false;

        var domain = value[(at + 1)..];
        if (!domain.Contains('.') || domain.StartsWith('.') || domain.EndsWith('.') || domain.Contains(".."))
            return false;

        normalized = value;
        return true;
    }
}
