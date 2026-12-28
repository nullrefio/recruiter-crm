namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// The words that opt a person out when they are the whole of a reply (decision D4): <c>STOP</c>,
/// <c>UNSUBSCRIBE</c>, <c>CANCEL</c>, <c>END</c> and <c>QUIT</c>, plus <c>STOPALL</c> (Twilio's own opt-out word, so a reply
/// Twilio treats as an opt-out is never one this system treats as a conversation).
/// </summary>
/// <remarks>
/// <para>
/// Matching is on the <b>whole</b> reply: trimmed, case-insensitive, and tolerant of trailing full stops and exclamation marks
/// ("Stop." counts). A reply that merely contains the word ("please stop calling my office") is not a keyword and is handled as
/// an ordinary reply, which a recruiter sees as a follow-up. That follows the carriers' keyword rule, and it keeps the match from
/// swallowing real conversation; the cost is that a sentence is not an automatic opt-out, so the recruiter must act on it.
/// </para>
/// <para>
/// <c>START</c>, <c>YES</c>, <c>UNSTOP</c> and <c>HELP</c> are deliberately not handled here: a new consent is recorded by a
/// person with the wording shown (<c>ConsentService.Record</c>), never granted automatically by a reply.
/// </para>
/// </remarks>
public static class OptOutKeywords
{
    /// <summary>The recognised keywords, upper case.</summary>
    public static readonly IReadOnlyList<string> All = ["STOP", "UNSUBSCRIBE", "CANCEL", "END", "QUIT", "STOPALL"];

    private const int LongestKeyword = 11;

    /// <summary>True when <paramref name="body"/> is, in full, one of the opt-out keywords.</summary>
    public static bool IsOptOut(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return false;

        // Cheap guard: anything this long cannot be just a keyword and a little punctuation.
        var trimmed = body.Trim();
        if (trimmed.Length > LongestKeyword + 4)
            return false;

        trimmed = trimmed.TrimEnd('.', '!').TrimEnd();
        return All.Any(keyword => string.Equals(keyword, trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
