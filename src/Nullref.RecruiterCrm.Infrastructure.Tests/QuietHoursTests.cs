namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class QuietHoursTests
{
    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0)
        => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(13, 0)]   // 08:00 in New York in January (UTC-5): first allowed minute
    [InlineData(18, 0)]   // 13:00
    [InlineData(1, 59)]   // 20:59 the previous evening: last allowed minute (next day UTC)
    public void Check_InsideTheWindowInTheRecipientsZone_IsAllowed(int utcHour, int utcMinute)
    {
        // Arrange: 2026-01-15, New York is UTC-5
        var day = utcHour == 1 ? 16 : 15;

        // Act
        var state = QuietHours.Check("America/New_York", Utc(2026, 1, day, utcHour, utcMinute));

        // Assert
        Assert.Equal(QuietHoursState.Allowed, state);
    }

    [Theory]
    [InlineData(12, 59)]  // 07:59 in New York
    [InlineData(2, 0)]    // 21:00 the previous evening: 21:00 itself is quiet
    [InlineData(7, 0)]    // 02:00
    public void Check_OutsideTheWindowInTheRecipientsZone_IsQuiet(int utcHour, int utcMinute)
    {
        // Arrange
        var day = utcHour is 2 or 7 ? 16 : 15;

        // Act
        var state = QuietHours.Check("America/New_York", Utc(2026, 1, day, utcHour, utcMinute));

        // Assert
        Assert.Equal(QuietHoursState.Quiet, state);
    }

    [Fact]
    public void Check_TheSameInstantInTwoZones_CanBeAllowedInOneAndQuietInTheOther()
    {
        // Arrange: 15:00 UTC in January is 10:00 in New York and 07:00 in Los Angeles.
        var instant = Utc(2026, 1, 15, 15);

        // Act / Assert
        Assert.Equal(QuietHoursState.Allowed, QuietHours.Check("America/New_York", instant));
        Assert.Equal(QuietHoursState.Quiet, QuietHours.Check("America/Los_Angeles", instant));
    }

    [Fact]
    public void Check_DaylightSavingTime_ShiftsTheWindowInUtc()
    {
        // Arrange: 12:30 UTC is 07:30 in New York in January (quiet) but 08:30 in July (UTC-4, allowed).
        // Act / Assert
        Assert.Equal(QuietHoursState.Quiet, QuietHours.Check("America/New_York", Utc(2026, 1, 15, 12, 30)));
        Assert.Equal(QuietHoursState.Allowed, QuietHours.Check("America/New_York", Utc(2026, 7, 15, 12, 30)));
    }

    [Fact]
    public void Check_UnspecifiedDateTimeKind_IsTreatedAsUtc()
    {
        // Arrange
        var unspecified = new DateTime(2026, 1, 15, 15, 0, 0, DateTimeKind.Unspecified);

        // Act / Assert
        Assert.Equal(QuietHoursState.Allowed, QuietHours.Check("America/New_York", unspecified));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("EST5EDT-not-a-zone")]
    public void Check_MissingOrUnknownZone_IsZoneUnknown(string? zoneId)
    {
        // Act / Assert
        Assert.Equal(QuietHoursState.ZoneUnknown, QuietHours.Check(zoneId, Utc(2026, 1, 15, 15)));
    }
}
