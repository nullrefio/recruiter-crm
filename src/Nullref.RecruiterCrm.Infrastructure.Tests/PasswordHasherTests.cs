namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_Password_UsesTheStandardFormat()
    {
        // Act
        var hash = PasswordHasher.Hash("Correct-horse-9");

        // Assert
        var parts = hash.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.Equal("210000", parts[0]);
        Assert.Equal(16, Convert.FromBase64String(parts[1]).Length);
        Assert.Equal(32, Convert.FromBase64String(parts[2]).Length);
    }

    [Fact]
    public void Hash_SamePasswordTwice_GivesDifferentHashes()
    {
        // Act
        var first = PasswordHasher.Hash("Correct-horse-9");
        var second = PasswordHasher.Hash("Correct-horse-9");

        // Assert
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        // Arrange
        var hash = PasswordHasher.Hash("Correct-horse-9");

        // Act / Assert
        Assert.True(PasswordHasher.Verify("Correct-horse-9", hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        // Arrange
        var hash = PasswordHasher.Hash("Correct-horse-9");

        // Act / Assert
        Assert.False(PasswordHasher.Verify("Correct-horse-8", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("1.2")]
    [InlineData("abc.def.ghi")]
    [InlineData("210000.!!!.???")]
    public void Verify_MalformedStoredHash_ReturnsFalseAndDoesNotThrow(string stored)
    {
        // Act / Assert
        Assert.False(PasswordHasher.Verify("Correct-horse-9", stored));
    }

    [Fact]
    public void Hash_EmptyPassword_Throws()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PasswordHasher.Hash(string.Empty));
    }
}
