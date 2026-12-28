using NodaTime;

namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// Which IANA time zone a US state is in, for the one purpose of choosing a prospect's zone when it is sourced from a
/// practice address (quiet hours use the recipient's zone).
/// </summary>
/// <remarks>
/// <b>Only states that lie wholly in one zone are mapped.</b> A state that spans zones (or whose offset rules differ
/// inside it) returns null, and a prospect with no zone is not texted at all (<c>TimeZoneUnknown</c>): guessing the
/// majority zone would text some people outside quiet hours. A recruiter can set the zone by hand on the prospect.
/// The spanning (and therefore unmapped) states are AK, AZ (Navajo Nation observes daylight time), FL, ID, IN, KS, KY,
/// MI, NE, NV (West Wendover), ND, OR, SD, TN and TX. The territories other than Puerto Rico are not mapped.
/// </remarks>
public static class UsTimeZones
{
    private const string Eastern = "America/New_York";
    private const string Central = "America/Chicago";
    private const string Mountain = "America/Denver";
    private const string Pacific = "America/Los_Angeles";

    private static readonly Dictionary<string, string> ByState = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AL"] = Central,
        ["AR"] = Central,
        ["CA"] = Pacific,
        ["CO"] = Mountain,
        ["CT"] = Eastern,
        ["DC"] = Eastern,
        ["DE"] = Eastern,
        ["GA"] = Eastern,
        ["HI"] = "Pacific/Honolulu",
        ["IA"] = Central,
        ["IL"] = Central,
        ["LA"] = Central,
        ["MA"] = Eastern,
        ["MD"] = Eastern,
        ["ME"] = Eastern,
        ["MN"] = Central,
        ["MO"] = Central,
        ["MS"] = Central,
        ["MT"] = Mountain,
        ["NC"] = Eastern,
        ["NH"] = Eastern,
        ["NJ"] = Eastern,
        ["NM"] = Mountain,
        ["NY"] = Eastern,
        ["OH"] = Eastern,
        ["OK"] = Central,
        ["PA"] = Eastern,
        ["PR"] = "America/Puerto_Rico",
        ["RI"] = Eastern,
        ["SC"] = Eastern,
        ["UT"] = Mountain,
        ["VA"] = Eastern,
        ["VT"] = Eastern,
        ["WA"] = Pacific,
        ["WI"] = Central,
        ["WV"] = Eastern,
        ["WY"] = Mountain,
    };

    /// <summary>The IANA zone id for a two-letter state code, or null when the state spans zones or is not mapped.</summary>
    public static string? FromStateCode(string? stateCode)
        => stateCode is not null && ByState.TryGetValue(stateCode.Trim(), out var zone) ? zone : null;

    /// <summary>True when <paramref name="timeZoneId"/> is an IANA zone id NodaTime knows.</summary>
    public static bool IsKnown(string? timeZoneId)
        => !string.IsNullOrWhiteSpace(timeZoneId) && DateTimeZoneProviders.Tzdb.GetZoneOrNull(timeZoneId.Trim()) is not null;
}
