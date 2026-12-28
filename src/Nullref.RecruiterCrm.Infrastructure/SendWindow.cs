using NodaTime;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// A sequence step's send window (step 8 stores it, step 9 applies it): the local hours of the recipient's day in which
/// the step may go out, <c>start</c> inclusive and <c>end</c> exclusive, so 9 to 17 means 09:00 to 16:59.
/// </summary>
/// <remarks>
/// <para>
/// The window is judged in the <b>recipient's</b> time zone by converting the UTC instant with the tz database. A zone that
/// is missing or unknown is treated as UTC: texts are refused earlier by the contact check (it needs the zone), and for an
/// email an approximate window is better than none.
/// </para>
/// <para>
/// This is a courtesy window, separate from <see cref="QuietHours"/>, which is the legal-ish floor for texts and is enforced
/// by the contact check. Weekends are not treated specially. A window that is not a valid range (start not before end, or
/// outside 0 to 24) is treated as always open rather than never open.
/// </para>
/// </remarks>
public static class SendWindow
{
    /// <summary>Whether <paramref name="utcNow"/> is inside the window in <paramref name="timeZoneId"/>.</summary>
    public static bool IsOpen(string? timeZoneId, int startHour, int endHour, DateTime utcNow)
    {
        if (!IsValid(startHour, endHour))
            return true;

        var hour = Local(timeZoneId, utcNow).Hour;
        return hour >= startHour && hour < endHour;
    }

    /// <summary>
    /// The first UTC instant at or after <paramref name="utcNow"/> at which the window is open: <paramref name="utcNow"/>
    /// itself when it is open now, otherwise the next local <paramref name="startHour"/>:00 (today's when the window has not
    /// opened yet, tomorrow's when it has closed). The result has <see cref="DateTimeKind.Utc"/>.
    /// </summary>
    public static DateTime NextOpen(string? timeZoneId, int startHour, int endHour, DateTime utcNow)
    {
        var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        if (IsOpen(timeZoneId, startHour, endHour, utc))
            return utc;

        var zone = Zone(timeZoneId);
        var local = Instant.FromDateTimeUtc(utc).InZone(zone).LocalDateTime;

        var date = local.Hour < startHour ? local.Date : local.Date.PlusDays(1);
        var opens = date.At(new LocalTime(startHour, 0));

        // AtLeniently resolves a start hour that does not exist (spring forward) or is repeated (fall back) without throwing.
        return zone.AtLeniently(opens).ToDateTimeUtc();
    }

    private static bool IsValid(int startHour, int endHour)
        => startHour >= 0 && endHour <= 24 && startHour < endHour;

    private static DateTimeZone Zone(string? timeZoneId)
        => string.IsNullOrWhiteSpace(timeZoneId)
            ? DateTimeZone.Utc
            : DateTimeZoneProviders.Tzdb.GetZoneOrNull(timeZoneId.Trim()) ?? DateTimeZone.Utc;

    private static LocalDateTime Local(string? timeZoneId, DateTime utcNow)
        => Instant.FromDateTimeUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).InZone(Zone(timeZoneId)).LocalDateTime;
}
