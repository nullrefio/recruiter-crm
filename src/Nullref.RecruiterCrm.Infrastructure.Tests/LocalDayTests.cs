namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class LocalDayTests
{
    [Fact]
    public void BoundsUtc_NewYorkEvening_IsTheNewYorkCalendarDay()
    {
        // Arrange: 23:00 on 9 March 2026 in New York (UTC-4 once daylight saving began on the 8th) is 03:00 UTC on the 10th.
        var now = new DateTime(2026, 3, 10, 3, 0, 0, DateTimeKind.Utc);

        // Act
        var (start, end) = LocalDay.BoundsUtc("America/New_York", now);

        // Assert
        Assert.Equal(new DateTime(2026, 3, 9, 4, 0, 0), start);
        Assert.Equal(new DateTime(2026, 3, 10, 4, 0, 0), end);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
    }

    [Fact]
    public void BoundsUtc_DayOfTheSpringForwardChange_IsTwentyThreeHoursLong()
    {
        // Arrange: noon in New York on 8 March 2026, the day the clocks went forward.
        var now = new DateTime(2026, 3, 8, 16, 0, 0, DateTimeKind.Utc);

        // Act
        var (start, end) = LocalDay.BoundsUtc("America/New_York", now);

        // Assert
        Assert.Equal(TimeSpan.FromHours(23), end - start);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not/AZone")]
    public void BoundsUtc_MissingOrUnknownZone_FallsBackToUtc(string? zone)
    {
        // Arrange
        var now = new DateTime(2026, 3, 10, 3, 0, 0, DateTimeKind.Utc);

        // Act
        var (start, end) = LocalDay.BoundsUtc(zone, now);

        // Assert
        Assert.Equal(new DateTime(2026, 3, 10, 0, 0, 0), start);
        Assert.Equal(new DateTime(2026, 3, 11, 0, 0, 0), end);
    }

    [Fact]
    public void BoundsUtc_InstantExactlyAtMidnight_BelongsToTheNewDay()
    {
        // Arrange: 04:00 UTC on 9 March 2026 is midnight in New York.
        var now = new DateTime(2026, 3, 9, 4, 0, 0, DateTimeKind.Utc);

        // Act
        var (start, _) = LocalDay.BoundsUtc("America/New_York", now);

        // Assert
        Assert.Equal(now, start);
    }
}
