namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class EmailAddressNormalizerTests
{
    [Theory]
    [InlineData("Dr.Smith@Example.COM", "dr.smith@example.com")]
    [InlineData("  a@b.co  ", "a@b.co")]
    [InlineData("first+tag@sub.example.org", "first+tag@sub.example.org")]
    public void Normalize_PlausibleAddress_ReturnsTrimmedLowerCase(string input, string expected)
    {
        // Act / Assert
        Assert.Equal(expected, EmailAddressNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign.example.com")]
    [InlineData("@example.com")]
    [InlineData("a@")]
    [InlineData("a@@example.com")]
    [InlineData("a@b@example.com")]
    [InlineData("a@nodot")]
    [InlineData("a@.example.com")]
    [InlineData("a@example.com.")]
    [InlineData("a@example..com")]
    [InlineData("a b@example.com")]
    [InlineData("Name <a@example.com>")]
    [InlineData("a@example.com, b@example.com")]
    public void Normalize_NotAnAddress_ReturnsNull(string? input)
    {
        // Act / Assert
        Assert.Null(EmailAddressNormalizer.Normalize(input));
    }

    [Fact]
    public void Normalize_LongerThanTheColumn_ReturnsNull()
    {
        // Arrange
        var input = new string('a', 250) + "@example.com";

        // Act / Assert
        Assert.Null(EmailAddressNormalizer.Normalize(input));
    }
}
