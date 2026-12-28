namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class OptOutKeywordsTests
{
    [Theory]
    [InlineData("STOP")]
    [InlineData("stop")]
    [InlineData("  Stop  ")]
    [InlineData("UNSUBSCRIBE")]
    [InlineData("Unsubscribe")]
    [InlineData("cancel")]
    [InlineData("END")]
    [InlineData("Quit")]
    [InlineData("STOPALL")]
    [InlineData("stop.")]
    [InlineData("STOP!")]
    [InlineData("\tstop\r\n")]
    public void IsOptOut_Keyword_ReturnsTrue(string body)
    {
        Assert.True(OptOutKeywords.IsOptOut(body));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("please stop calling my office")]
    [InlineData("stop texting me")]
    [InlineData("I want to unsubscribe from everything")]
    [InlineData("stopped")]
    [InlineData("no")]
    [InlineData("yes")]
    [InlineData("START")]
    [InlineData("UNSTOP")]
    [InlineData("HELP")]
    [InlineData("endless")]
    [InlineData("STOP STOP STOP")]
    public void IsOptOut_NotAKeyword_ReturnsFalse(string? body)
    {
        Assert.False(OptOutKeywords.IsOptOut(body));
    }

    [Fact]
    public void All_ContainsTheFiveRequiredWords()
    {
        foreach (var word in new[] { "STOP", "UNSUBSCRIBE", "CANCEL", "END", "QUIT" })
            Assert.Contains(word, OptOutKeywords.All);
    }
}
