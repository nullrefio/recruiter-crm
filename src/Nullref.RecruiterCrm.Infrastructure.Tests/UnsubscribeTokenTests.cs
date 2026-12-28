namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class UnsubscribeTokenTests
{
    private const string Key = "unit-test-unsubscribe-key-0123456789-abcdef";

    [Fact]
    public void CreateThenVerify_RoundTripsTheContactPoint()
    {
        var id = Guid.NewGuid();

        var token = UnsubscribeToken.Create(Key, id);

        Assert.True(UnsubscribeToken.TryVerify(Key, token, out var found));
        Assert.Equal(id, found);
    }

    [Fact]
    public void Create_IsDeterministicAndUrlSafe()
    {
        var id = Guid.NewGuid();

        var a = UnsubscribeToken.Create(Key, id);
        var b = UnsubscribeToken.Create(Key, id);

        Assert.Equal(a, b);
        Assert.DoesNotContain('+', a);
        Assert.DoesNotContain('/', a);
        Assert.DoesNotContain('=', a);
    }

    [Fact]
    public void TryVerify_WrongKey_IsRejected()
    {
        var token = UnsubscribeToken.Create(Key, Guid.NewGuid());

        Assert.False(UnsubscribeToken.TryVerify(Key + "x", token, out var found));
        Assert.Equal(Guid.Empty, found);
    }

    [Fact]
    public void TryVerify_TokenForAnotherContactPoint_IsRejected()
    {
        // Take the id part of one token and the signature of another.
        var a = UnsubscribeToken.Create(Key, Guid.NewGuid()).Split('.');
        var b = UnsubscribeToken.Create(Key, Guid.NewGuid()).Split('.');

        Assert.False(UnsubscribeToken.TryVerify(Key, $"{a[0]}.{b[1]}", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nodot")]
    [InlineData("a.b.c")]
    [InlineData("!!!.???")]
    [InlineData("AAAA.AAAA")]
    public void TryVerify_MalformedToken_ReturnsFalseAndNeverThrows(string? token)
    {
        Assert.False(UnsubscribeToken.TryVerify(Key, token, out var found));
        Assert.Equal(Guid.Empty, found);
    }

    [Fact]
    public void TryVerify_ShortKey_IsRejected()
    {
        var token = UnsubscribeToken.Create(Key, Guid.NewGuid());

        Assert.False(UnsubscribeToken.TryVerify("short", token, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public void Create_ShortKey_Throws(string key)
    {
        Assert.Throws<ArgumentException>(() => UnsubscribeToken.Create(key, Guid.NewGuid()));
    }

    [Fact]
    public void BuildUrl_JoinsTheBaseAddressAndToken()
    {
        var id = Guid.NewGuid();

        var url = UnsubscribeToken.BuildUrl("https://crm.example.com/", Key, id);

        Assert.Equal($"https://crm.example.com/unsubscribe/{UnsubscribeToken.Create(Key, id)}", url);
    }
}
