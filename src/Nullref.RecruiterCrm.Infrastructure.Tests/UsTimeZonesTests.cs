namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class UsTimeZonesTests
{
    [Theory]
    [InlineData("GA", "America/New_York")]
    [InlineData("ga", "America/New_York")]
    [InlineData(" NY ", "America/New_York")]
    [InlineData("IL", "America/Chicago")]
    [InlineData("CO", "America/Denver")]
    [InlineData("CA", "America/Los_Angeles")]
    [InlineData("HI", "Pacific/Honolulu")]
    [InlineData("PR", "America/Puerto_Rico")]
    public void FromStateCode_StateInOneZone_ReturnsThatZone(string state, string expected)
    {
        // Act / Assert
        Assert.Equal(expected, UsTimeZones.FromStateCode(state));
    }

    [Theory]
    [InlineData("TX")]
    [InlineData("FL")]
    [InlineData("TN")]
    [InlineData("IN")]
    [InlineData("KY")]
    [InlineData("AZ")]
    [InlineData("AK")]
    [InlineData("XX")]
    [InlineData("")]
    [InlineData(null)]
    public void FromStateCode_StateSpanningZonesOrUnknown_ReturnsNull(string? state)
    {
        // Act / Assert
        Assert.Null(UsTimeZones.FromStateCode(state));
    }

    [Fact]
    public void FromStateCode_EveryMappedState_ReturnsAZoneNodaTimeKnows()
    {
        // Arrange
        var mapped = new List<string>();
        for (var a = 'A'; a <= 'Z'; a++)
        {
            for (var b = 'A'; b <= 'Z'; b++)
            {
                var zone = UsTimeZones.FromStateCode($"{a}{b}");
                if (zone is null) continue;
                mapped.Add($"{a}{b}");
                Assert.True(UsTimeZones.IsKnown(zone), $"{a}{b} maps to {zone}, which NodaTime does not know.");
            }
        }

        // Assert: 35 single-zone states, DC and Puerto Rico. A change here is a change to who can be texted.
        Assert.Equal(37, mapped.Count);
    }

    [Theory]
    [InlineData("America/Chicago", true)]
    [InlineData("Pacific/Honolulu", true)]
    [InlineData("Mars/Olympus_Mons", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsKnown_ZoneId_MatchesTzdb(string? zone, bool expected)
    {
        // Act / Assert
        Assert.Equal(expected, UsTimeZones.IsKnown(zone));
    }
}
