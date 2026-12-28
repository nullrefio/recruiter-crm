namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class PhoneNumberNormalizerTests
{
    [Theory]
    [InlineData("(404) 555-0100", "+14045550100")]
    [InlineData("404.555.0100", "+14045550100")]
    [InlineData("404 555 0100", "+14045550100")]
    [InlineData("4045550100", "+14045550100")]
    [InlineData("1-404-555-0100", "+14045550100")]
    [InlineData("  +1 (404) 555-0100  ", "+14045550100")]
    [InlineData("+14045550100", "+14045550100")]
    [InlineData("404-555-0100 x23", "+14045550100")]
    [InlineData("404-555-0100 ext. 23", "+14045550100")]
    [InlineData("404-555-0100 Extension 23", "+14045550100")]
    [InlineData("404-555-0100 #23", "+14045550100")]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    public void Normalize_ReadablePhoneNumber_ReturnsE164(string input, string expected)
    {
        // Act
        var result = PhoneNumberNormalizer.Normalize(input);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("555-0100")]
    [InlineData("(104) 555-0100")]
    [InlineData("(404) 155-0100")]
    [InlineData("0404550100")]
    [InlineData("404-555-0100 call me")]
    [InlineData("+1 404 555 010")]
    [InlineData("+1 104 555 0100")]
    [InlineData("+0 404 555 0100")]
    [InlineData("+12345")]
    [InlineData("404+555+0100")]
    [InlineData("x23")]
    public void Normalize_NotAPhoneNumber_ReturnsNull(string? input)
    {
        // Act / Assert
        Assert.Null(PhoneNumberNormalizer.Normalize(input));
        Assert.False(PhoneNumberNormalizer.TryNormalize(input, out var e164));
        Assert.Equal(string.Empty, e164);
    }

    [Fact]
    public void Normalize_SameNumberWrittenTwoWays_GivesTheSameValue()
    {
        // Act
        var first = PhoneNumberNormalizer.Normalize("(404) 555-0100");
        var second = PhoneNumberNormalizer.Normalize("+1 404-555-0100 ext 9");

        // Assert
        Assert.NotNull(first);
        Assert.Equal(first, second);
    }
}
