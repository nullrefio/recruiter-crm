using NodaTime;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>What <see cref="QuietHours.Check"/> found.</summary>
public enum QuietHoursState
{
    /// <summary>The zone is missing or not an IANA zone NodaTime knows, so the local time cannot be worked out.</summary>
    ZoneUnknown = 0,

    /// <summary>Inside the permitted window in the recipient's zone.</summary>
    Allowed = 1,

    /// <summary>Outside the permitted window in the recipient's zone.</summary>
    Quiet = 2,
}

/// <summary>
/// The permitted window for texting a prospect: <b>08:00 to 20:59 local time in the recipient's time zone</b> (decision D4).
/// The recipient's zone, never the recruiter's and never the server's.
/// </summary>
/// <remarks>
/// The window is a policy choice made conservative on purpose: the TCPA's own limit is 08:00 to 21:00, and
/// 21:00 itself counts as quiet here. A moment is judged by converting the UTC instant to the recipient's wall clock
/// with the tz database, so daylight saving is handled by the database and not by this code.
/// </remarks>
public static class QuietHours
{
    /// <summary>The first local hour (inclusive) at which a text may go out.</summary>
    public const int FirstAllowedHour = 8;

    /// <summary>The first local hour (exclusive upper bound) at which a text may no longer go out.</summary>
    public const int FirstQuietHour = 21;

    /// <summary>Whether <paramref name="utcNow"/> is inside the window in <paramref name="timeZoneId"/>.</summary>
    /// <param name="timeZoneId">IANA zone id, for example <c>America/Chicago</c>.</param>
    /// <param name="utcNow">An instant, treated as UTC whatever its <see cref="DateTime.Kind"/> says.</param>
    public static QuietHoursState Check(string? timeZoneId, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return QuietHoursState.ZoneUnknown;

        var zone = DateTimeZoneProviders.Tzdb.GetZoneOrNull(timeZoneId.Trim());
        if (zone is null)
            return QuietHoursState.ZoneUnknown;

        var instant = Instant.FromDateTimeUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
        var hour = instant.InZone(zone).Hour;

        return hour >= FirstAllowedHour && hour < FirstQuietHour ? QuietHoursState.Allowed : QuietHoursState.Quiet;
    }
}
