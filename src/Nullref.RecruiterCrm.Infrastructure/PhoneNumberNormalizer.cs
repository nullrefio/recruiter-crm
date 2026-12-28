using System.Text.RegularExpressions;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// Turns a phone number as a person writes it into E.164 (<c>+14045550100</c>), the one form stored in
/// <c>contact_point.value</c> and <c>suppression.normalized_value</c>, so a suppression, a consent record and an inbound
/// STOP reply all match on exact string equality.
/// </summary>
/// <remarks>
/// <para>
/// North American numbers are the default: ten digits, or eleven starting with 1, become <c>+1</c> plus ten digits, and the
/// area code and exchange must not start with 0 or 1 (the North American Numbering Plan rule). An explicit
/// <c>+</c> number from elsewhere is accepted as E.164 when it has 8 to 15 digits and does not start with 0; the sender
/// decides whether it can reach it.
/// </para>
/// <para>
/// A trailing extension (<c>x123</c>, <c>ext. 123</c>, <c>#123</c>) is dropped: an extension is not part of the
/// number a text or a suppression refers to. The original text stays in <c>contact_point.entered_value</c>.
/// </para>
/// <para>
/// Pure and never throws. Anything it cannot read as a phone number is rejected rather than guessed at.
/// </para>
/// </remarks>
public static class PhoneNumberNormalizer
{
    private static readonly Regex ExtensionPattern = new(
        @"\s*(?:ext\.?|extension|x|#)\s*\d+\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>The E.164 form, or null when <paramref name="input"/> is not a phone number.</summary>
    public static string? Normalize(string? input)
        => TryNormalize(input, out var e164) ? e164 : null;

    public static bool TryNormalize(string? input, out string e164)
    {
        e164 = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var text = ExtensionPattern.Replace(input.Trim(), string.Empty);
        if (text.Length == 0) return false;

        var hasPlus = false;
        var digits = new System.Text.StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
            }
            else if (c == '+' && i == 0)
            {
                hasPlus = true;
            }
            else if (c is ' ' or '(' or ')' or '-' or '.')
            {
                // formatting only
            }
            else
            {
                return false;
            }
        }

        var number = digits.ToString();

        if (hasPlus)
        {
            if (number.Length is < 8 or > 15 || number[0] == '0') return false;
            if (number[0] == '1' && !(number.Length == 11 && IsNanp(number[1..]))) return false;
            e164 = "+" + number;
            return true;
        }

        if (number.Length == 11 && number[0] == '1')
            number = number[1..];

        if (number.Length != 10 || !IsNanp(number)) return false;

        e164 = "+1" + number;
        return true;
    }

    // Area code and exchange both start with 2-9.
    private static bool IsNanp(string tenDigits)
        => tenDigits.Length == 10 && tenDigits[0] is >= '2' and <= '9' && tenDigits[3] is >= '2' and <= '9';
}
