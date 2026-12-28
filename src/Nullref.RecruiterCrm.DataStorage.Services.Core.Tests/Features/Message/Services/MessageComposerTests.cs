using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Message.Services;

/// <summary>The composer is pure, so these tests need no database.</summary>
public class MessageComposerTests
{
    private const string Url = "https://crm.example.com/unsubscribe/abc.def";
    private const string Address = "100 Main Street, Atlanta, GA 30301";

    private static Dictionary<string, string?> Values(params (string Key, string? Value)[] pairs)
        => pairs.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);

    // ------------------------------------------------------------------------------------------ text

    [Fact]
    public void ComposeSms_FillsFieldsAndAddsTheOptOutLine()
    {
        var body = MessageComposer.ComposeSms("Hi {{first_name}}, roles in {{state}}.", Values(("first_name", "Pat"), ("state", "GA")));

        Assert.Equal("Hi Pat, roles in GA.\nReply STOP to opt out.", body);
    }

    [Theory]
    [InlineData("Hi. Reply STOP to unsubscribe.")]
    [InlineData("hi. text stop to opt out")]
    [InlineData("STOP")]
    public void ComposeSms_ABodyThatAlreadyMentionsStop_IsNotGivenASecondLine(string template)
    {
        var body = MessageComposer.ComposeSms(template, Values());

        Assert.DoesNotContain(MessageComposer.SmsOptOutLine, body);
    }

    [Fact]
    public void ComposeSms_StoppingIsNotTheWordStop()
    {
        var body = MessageComposer.ComposeSms("Stopping by next week?", Values());

        Assert.EndsWith(MessageComposer.SmsOptOutLine, body);
    }

    [Fact]
    public void ComposeSms_MissingValuesUseTheFallbackNeverABlank()
    {
        var body = MessageComposer.ComposeSms("Hi {{first_name}}!", Values(("first_name", null)));

        Assert.StartsWith("Hi there!", body);
    }

    // ------------------------------------------------------------------------------------------ email

    [Fact]
    public void ComposeEmail_AddsAFooterWithTheAddressAndTheLink_WhenTheTemplateHasNeither()
    {
        var (subject, body) = MessageComposer.ComposeEmail("Roles for {{first_name}}", "Hello {{first_name}}", Values(("first_name", "Pat")), Url, Address);

        Assert.Equal("Roles for Pat", subject);
        Assert.Equal($"Hello Pat\n\n--\n{Address}\nTo stop receiving emails from us, unsubscribe here: {Url}", body);
    }

    [Fact]
    public void ComposeEmail_ATemplateThatPlacesBoth_IsNotGivenADuplicateFooter()
    {
        var values = Values(("unsubscribe_url", Url), ("postal_address", Address));

        var (_, body) = MessageComposer.ComposeEmail("Hi", "Hello\n\n{{postal_address}}\n{{unsubscribe_url}}", values, Url, Address);

        Assert.DoesNotContain("--", body);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(body, System.Text.RegularExpressions.Regex.Escape(Url)));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(body, System.Text.RegularExpressions.Regex.Escape(Address)));
    }

    [Fact]
    public void ComposeEmail_ATemplateThatPlacesOnlyTheAddress_GetsOnlyTheLinkAdded()
    {
        var values = Values(("postal_address", Address));

        var (_, body) = MessageComposer.ComposeEmail("Hi", "Hello\n{{postal_address}}", values, Url, Address);

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(body, System.Text.RegularExpressions.Regex.Escape(Address)));
        Assert.EndsWith($"unsubscribe here: {Url}", body);
    }

    [Fact]
    public void ComposeEmail_ASubjectCannotCarryALineBreak()
    {
        var (subject, _) = MessageComposer.ComposeEmail("Hi {{first_name}}", "Body", Values(("first_name", "Pat\r\nBcc: x@example.com")), Url, Address);

        Assert.DoesNotContain('\n', subject);
        Assert.DoesNotContain('\r', subject);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ComposeEmail_ABlankSubject_GetsTheFallback(string? template)
    {
        var (subject, _) = MessageComposer.ComposeEmail(template, "Body", Values(), Url, Address);

        Assert.Equal(MessageComposer.FallbackSubject, subject);
    }
}
