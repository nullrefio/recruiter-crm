namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("abcdefghi1")]
    [InlineData("Correct-horse-9")]
    [InlineData("1234567890a")]
    public void Validate_AcceptablePassword_ReturnsNull(string password)
    {
        // Act / Assert
        Assert.Null(PasswordPolicy.Validate(password));
        Assert.True(PasswordPolicy.IsValid(password));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short1a")]
    [InlineData("onlyletterslongenough")]
    [InlineData("12345678901234")]
    public void Validate_UnacceptablePassword_ReturnsAReason(string? password)
    {
        // Act
        var reason = PasswordPolicy.Validate(password);

        // Assert
        Assert.False(string.IsNullOrEmpty(reason));
        Assert.False(PasswordPolicy.IsValid(password));
    }

    [Fact]
    public void Validate_PasswordLongerThanTheMaximum_ReturnsAReason()
    {
        // Arrange
        var tooLong = new string('a', PasswordPolicy.MaximumLength) + "1";

        // Act / Assert
        Assert.NotNull(PasswordPolicy.Validate(tooLong));
    }
}
