namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class SendWindowTests
{
    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0)
        => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    // 2026-01-15: New York is UTC-5, so 14:00 UTC is 09:00 there.

    [Theory]
    [InlineData(14, 0, true)]    // 09:00 local: the first minute is inside
    [InlineData(21, 59, true)]   // 16:59 local: the last minute is inside
    [InlineData(22, 0, false)]   // 17:00 local: the end is exclusive
    [InlineData(13, 59, false)]  // 08:59 local
    public void IsOpen_UsesTheRecipientsLocalHour(int utcHour, int utcMinute, bool expected)
    {
        var open = SendWindow.IsOpen("America/New_York", 9, 17, Utc(2026, 1, 15, utcHour, utcMinute));

        Assert.Equal(expected, open);
    }

    [Fact]
    public void IsOpen_TheSameInstantCanBeOpenInOneZoneAndClosedInAnother()
    {
        var instant = Utc(2026, 1, 15, 14, 0);

        Assert.True(SendWindow.IsOpen("America/New_York", 9, 17, instant));   // 09:00
        Assert.False(SendWindow.IsOpen("America/Los_Angeles", 9, 17, instant)); // 06:00
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not/AZone")]
    public void IsOpen_UnknownZone_IsJudgedInUtc(string? zone)
    {
        Assert.True(SendWindow.IsOpen(zone, 9, 17, Utc(2026, 1, 15, 10)));
        Assert.False(SendWindow.IsOpen(zone, 9, 17, Utc(2026, 1, 15, 20)));
    }

    [Theory]
    [InlineData(9, 9)]    // empty
    [InlineData(17, 9)]   // backwards
    [InlineData(-1, 17)]
    [InlineData(9, 25)]
    public void IsOpen_InvalidRange_IsAlwaysOpen(int start, int end)
    {
        Assert.True(SendWindow.IsOpen("America/New_York", start, end, Utc(2026, 1, 15, 8)));
    }

    [Fact]
    public void NextOpen_AlreadyOpen_IsNow()
    {
        var now = Utc(2026, 1, 15, 15, 30);

        Assert.Equal(now, SendWindow.NextOpen("America/New_York", 9, 17, now));
    }

    [Fact]
    public void NextOpen_BeforeTheWindow_IsTodaysStart()
    {
        // 12:00 UTC is 07:00 in New York; the window opens at 09:00 there, 14:00 UTC.
        var next = SendWindow.NextOpen("America/New_York", 9, 17, Utc(2026, 1, 15, 12));

        Assert.Equal(Utc(2026, 1, 15, 14), next);
        Assert.Equal(DateTimeKind.Utc, next.Kind);
    }

    [Fact]
    public void NextOpen_AfterTheWindow_IsTomorrowsStart()
    {
        // 23:00 UTC is 18:00 in New York; the next opening is 09:00 on the 16th, 14:00 UTC.
        var next = SendWindow.NextOpen("America/New_York", 9, 17, Utc(2026, 1, 15, 23));

        Assert.Equal(Utc(2026, 1, 16, 14), next);
    }

    [Fact]
    public void NextOpen_ReturnsAnInstantInsideTheWindow()
    {
        var now = Utc(2026, 7, 4, 3);

        var next = SendWindow.NextOpen("America/Chicago", 9, 17, now);

        Assert.True(next > now);
        Assert.True(SendWindow.IsOpen("America/Chicago", 9, 17, next));
    }

    [Fact]
    public void NextOpen_AcrossTheSpringForwardGap_StillLandsInsideTheWindow()
    {
        // 2026-03-08 is the US spring-forward day. A window that opens at 02:00 has no 02:00 that day.
        var now = Utc(2026, 3, 8, 6); // 01:00 in New York (UTC-5)

        var next = SendWindow.NextOpen("America/New_York", 2, 10, now);

        Assert.True(next >= now);
        Assert.True(SendWindow.IsOpen("America/New_York", 2, 10, next));
    }
}
