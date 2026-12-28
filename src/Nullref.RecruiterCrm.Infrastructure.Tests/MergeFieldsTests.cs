using Nullref.RecruiterCrm.Domain.Types;
namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class MergeFieldsTests
{
    private static Dictionary<string, string?> Values(params (string Key, string? Value)[] pairs)
        => pairs.ToDictionary(x => x.Key, x => x.Value);

    // ------------------------------------------------------------------------------------------ Analyze

    [Fact]
    public void Analyze_KnownFields_ListsEachOnceInLowerCase()
    {
        // Act
        var result = MergeFields.Analyze("Hi {{First_Name}}, {{ first_name }} and {{city}}.");

        // Assert
        Assert.Equal(new[] { "first_name", "city" }, result.Fields);
        Assert.Empty(result.Unknown);
        Assert.False(result.HasStrayBraces);
    }

    [Fact]
    public void Analyze_UnknownField_IsReported()
    {
        // Act
        var result = MergeFields.Analyze("Hi {{first_name}}, your {{salary}} is {{salary}}.");

        // Assert
        Assert.Equal(new[] { "salary" }, result.Unknown);
        Assert.Equal(new[] { "first_name" }, result.Fields);
    }

    [Theory]
    [InlineData("Hi {{first_name")]
    [InlineData("Hi first_name}}")]
    [InlineData("Hi {{first name}}")]
    [InlineData("Hi {{ }}")]
    [InlineData("{{first_name}}}}")]
    public void Analyze_MalformedBraces_AreStray(string text)
    {
        // Act
        var result = MergeFields.Analyze(text);

        // Assert
        Assert.True(result.HasStrayBraces);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("No fields here, and single { braces } are fine.")]
    public void Analyze_NoFields_IsClean(string? text)
    {
        // Act
        var result = MergeFields.Analyze(text);

        // Assert
        Assert.Empty(result.Fields);
        Assert.Empty(result.Unknown);
        Assert.False(result.HasStrayBraces);
    }

    // ------------------------------------------------------------------------------------------ Problems

    [Fact]
    public void Problems_UnknownFieldAndStrayBraces_NamesBoth()
    {
        // Act
        var problems = MergeFields.Problems("Hi {{nickname}} and {{", ChannelConstants.Email, "The body");

        // Assert
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, x => x.Contains("{{nickname}}"));
        Assert.Contains(problems, x => x.Contains("stray"));
    }

    [Fact]
    public void Problems_EmailOnlyFieldInASms_IsRefused()
    {
        // Act
        var problems = MergeFields.Problems("Opt out: {{unsubscribe_url}}", ChannelConstants.Sms, "The body");

        // Assert
        Assert.Single(problems);
        Assert.Contains("{{unsubscribe_url}}", problems[0]);
    }

    [Fact]
    public void Problems_EmailOnlyFieldInAnEmail_IsFine()
    {
        // Act
        var problems = MergeFields.Problems("Opt out: {{unsubscribe_url}} {{postal_address}}", ChannelConstants.Email, "The body");

        // Assert
        Assert.Empty(problems);
    }

    [Fact]
    public void Problems_EveryKnownFieldInAnEmail_IsFine()
    {
        // Arrange
        var text = string.Join(" ", MergeFields.All.Select(x => "{{" + x.Name + "}}"));

        // Act
        var problems = MergeFields.Problems(text, ChannelConstants.Email, "The body");

        // Assert
        Assert.Empty(problems);
    }

    // ------------------------------------------------------------------------------------------ Render

    [Fact]
    public void Render_KnownFields_AreReplaced()
    {
        // Act
        var result = MergeFields.Render("Hi {{first_name}} in {{ city }}!", Values(("first_name", "Alex"), ("city", "Atlanta")));

        // Assert
        Assert.Equal("Hi Alex in Atlanta!", result);
    }

    [Fact]
    public void Render_MissingOrBlankValue_UsesTheFallback()
    {
        // Act
        var result = MergeFields.Render("Hi {{first_name}}, I see you work in {{city}} on {{specialty}}.", Values(("first_name", "  "), ("city", null)));

        // Assert
        Assert.Equal("Hi there, I see you work in your area on your specialty.", result);
    }

    [Fact]
    public void Render_ValueThatLooksLikeAField_IsNotExpanded()
    {
        // Act
        var result = MergeFields.Render("Hi {{first_name}}", Values(("first_name", "{{last_name}}"), ("last_name", "Rivera")));

        // Assert
        Assert.Equal("Hi {{last_name}}", result);
    }

    [Fact]
    public void Render_KeysAreMatchedIgnoringCase()
    {
        // Act
        var result = MergeFields.Render("{{FIRST_NAME}}", Values(("First_Name", "Alex")));

        // Assert
        Assert.Equal("Alex", result);
    }

    [Fact]
    public void Render_ControlCharactersInAValue_BecomeSpaces()
    {
        // Act
        var result = MergeFields.Render("Hi {{first_name}}", Values(("first_name", "Alex\r\nBcc: someone@example.com")));

        // Assert
        Assert.Equal("Hi Alex  Bcc: someone@example.com", result);
        Assert.DoesNotContain('\n', result);
    }

    [Fact]
    public void Render_UnknownFieldInAnUnsavedTemplate_BecomesEmpty()
    {
        // Act
        var result = MergeFields.Render("a{{nickname}}b", Values());

        // Assert
        Assert.Equal("ab", result);
    }

    [Fact]
    public void Render_NullText_IsEmpty()
    {
        Assert.Equal(string.Empty, MergeFields.Render(null, Values()));
    }

    [Fact]
    public void RenderSingleLine_LineBreaksInTheTemplate_BecomeOneSpace()
    {
        // Act
        var result = MergeFields.RenderSingleLine("Roles for\r\n {{first_name}}\t now ", Values(("first_name", "Alex")));

        // Assert
        Assert.Equal("Roles for Alex now", result);
    }

    [Fact]
    public void All_NamesAreUniqueLowerCaseSnakeCase()
    {
        // Assert
        Assert.Equal(MergeFields.All.Count, MergeFields.All.Select(x => x.Name).Distinct().Count());
        Assert.All(MergeFields.All, x => Assert.Matches("^[a-z][a-z0-9_]*$", x.Name));
    }
}
