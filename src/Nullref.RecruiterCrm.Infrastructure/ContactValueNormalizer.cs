namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// One entry point for "make this contact value comparable", so contact points, consent checks and the suppression list
/// can never normalise differently: E.164 for a phone, trimmed lower-case for an email.
/// </summary>
public static class ContactValueNormalizer
{
    /// <summary>True when <paramref name="input"/> is a usable value of <paramref name="type"/>; <paramref name="normalized"/> is then the stored form.</summary>
    public static bool TryNormalize(ContactPointTypeConstants type, string? input, out string normalized)
    {
        switch (type)
        {
            case ContactPointTypeConstants.Email:
                return EmailAddressNormalizer.TryNormalize(input, out normalized);
            case ContactPointTypeConstants.Phone:
                return PhoneNumberNormalizer.TryNormalize(input, out normalized);
            default:
                normalized = string.Empty;
                return false;
        }
    }

    /// <summary>The normalised value, or null when it is not a usable value of that type.</summary>
    public static string? Normalize(ContactPointTypeConstants type, string? input)
        => TryNormalize(type, input, out var normalized) ? normalized : null;
}
