using NodaTime;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// The start and end of "today" in a person's time zone, as UTC instants, for "due today" and "overdue" lists.
/// </summary>
/// <remarks>
/// A zone that is missing or that the tz database does not know falls back to UTC rather than failing a list page. The
/// day is the zone's calendar day, so on a daylight saving change it is 23 or 25 hours long, which is correct.
/// </remarks>
public static class LocalDay
{
    /// <summary>
    /// The UTC instants at which the local day containing <paramref name="utcNow"/> starts (inclusive) and ends (exclusive).
    /// </summary>
    /// <param name="timeZoneId">IANA zone id, for example <c>America/Chicago</c>.</param>
    /// <param name="utcNow">An instant, treated as UTC whatever its <see cref="DateTime.Kind"/> says.</param>
    public static (DateTime StartUtc, DateTime EndUtc) BoundsUtc(string? timeZoneId, DateTime utcNow)
    {
        var zone = (string.IsNullOrWhiteSpace(timeZoneId) ? null : DateTimeZoneProviders.Tzdb.GetZoneOrNull(timeZoneId.Trim()))
            ?? DateTimeZone.Utc;

        var instant = Instant.FromDateTimeUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
        var today = instant.InZone(zone).Date;

        var start = today.AtStartOfDayInZone(zone).ToInstant().ToDateTimeUtc();
        var end = today.PlusDays(1).AtStartOfDayInZone(zone).ToInstant().ToDateTimeUtc();
        return (start, end);
    }
}
