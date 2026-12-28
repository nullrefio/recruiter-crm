using Nullref.RecruiterCrm.Domain.Types;

namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class ContactValueNormalizerTests
{
    [Fact]
    public void Normalize_Email_UsesTheEmailRules()
    {
        // Act / Assert
        Assert.Equal("a@example.com", ContactValueNormalizer.Normalize(ContactPointTypeConstants.Email, " A@Example.com "));
    }

    [Fact]
    public void Normalize_Phone_ReturnsE164()
    {
        // Act / Assert
        Assert.Equal("+14045550100", ContactValueNormalizer.Normalize(ContactPointTypeConstants.Phone, "(404) 555-0100"));
    }

    [Fact]
    public void Normalize_PhoneTypeGivenAnEmail_ReturnsNull()
    {
        // Act / Assert
        Assert.Null(ContactValueNormalizer.Normalize(ContactPointTypeConstants.Phone, "a@example.com"));
    }

    [Fact]
    public void Normalize_UnknownType_ReturnsNull()
    {
        // Act / Assert
        Assert.Null(ContactValueNormalizer.Normalize(ContactPointTypeConstants.Unknown, "a@example.com"));
    }
}
