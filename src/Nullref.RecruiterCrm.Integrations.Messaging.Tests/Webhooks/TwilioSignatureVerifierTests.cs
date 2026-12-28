using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class TwilioSignatureVerifierTests
{
    // The worked example from Twilio's security documentation for request validation.
    private const string DocUrl = "https://mycompany.com/myapp.php?foo=1&bar=2";
    private const string DocToken = "12345";
    private const string DocSignature = "GvWf1cFY/Q7PnoempGyD5oXAezc=";

    private static Dictionary<string, string> DocForm() => new()
    {
        ["CallSid"] = "CA1234567890ABCDE",
        ["Caller"] = "+14158675310",
        ["Digits"] = "1234",
        ["From"] = "+14158675310",
        ["To"] = "+18005551212",
    };

    [Fact]
    public void Compute_TheDocumentationExample_GivesTheDocumentedSignature()
    {
        var signature = TwilioSignatureVerifier.Compute(DocToken, DocUrl, DocForm());

        Assert.Equal(DocSignature, signature);
    }

    [Fact]
    public void Verify_TheDocumentationExample_IsValid()
    {
        Assert.True(TwilioSignatureVerifier.Verify(DocToken, DocUrl, DocForm(), DocSignature));
    }

    [Fact]
    public void Verify_ParameterOrderInTheRequest_DoesNotMatter()
    {
        var reversed = DocForm().Reverse().ToList();

        Assert.True(TwilioSignatureVerifier.Verify(DocToken, DocUrl, reversed, DocSignature));
    }

    [Fact]
    public void Verify_BadSignature_IsRejected()
    {
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, DocForm(), "AAAAAAAAAAAAAAAAAAAAAAAAAAA="));
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, DocForm(), DocSignature.ToLowerInvariant()));
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, DocForm(), DocSignature + "A"));
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, DocForm(), "x"));
    }

    [Fact]
    public void Verify_ATamperedField_IsRejected()
    {
        var form = DocForm();
        form["Digits"] = "9999";

        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, form, DocSignature));
    }

    [Fact]
    public void Verify_AnExtraField_IsRejected()
    {
        var form = DocForm();
        form["Body"] = "injected";

        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, form, DocSignature));
    }

    [Fact]
    public void Verify_AnotherUrl_IsRejected()
    {
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, "https://evil.example.com/myapp.php?foo=1&bar=2", DocForm(), DocSignature));
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, "http://mycompany.com/myapp.php?foo=1&bar=2", DocForm(), DocSignature));
    }

    [Fact]
    public void Verify_AnotherToken_IsRejected()
    {
        Assert.False(TwilioSignatureVerifier.Verify("54321", DocUrl, DocForm(), DocSignature));
    }

    [Fact]
    public void Verify_ARepeatedFieldName_IsSignedByNameThenValue()
    {
        var pairs = new List<KeyValuePair<string, string>> { new("A", "2"), new("A", "1"), new("B", "x") };
        var signature = TwilioSignatureVerifier.Compute("t", "https://h/p", pairs);

        var shuffled = new List<KeyValuePair<string, string>> { new("B", "x"), new("A", "1"), new("A", "2") };
        Assert.True(TwilioSignatureVerifier.Verify("t", "https://h/p", shuffled, signature));
    }

    [Theory]
    [InlineData(null, "https://h/p", "sig")]
    [InlineData("", "https://h/p", "sig")]
    [InlineData("t", null, "sig")]
    [InlineData("t", " ", "sig")]
    [InlineData("t", "https://h/p", null)]
    [InlineData("t", "https://h/p", "")]
    [InlineData("t", "https://h/p", "   ")]
    public void Verify_MissingInput_IsRejectedAndNeverThrows(string? token, string? url, string? signature)
    {
        Assert.False(TwilioSignatureVerifier.Verify(token, url, DocForm(), signature));
    }

    [Fact]
    public void Verify_NoForm_IsRejected()
    {
        Assert.False(TwilioSignatureVerifier.Verify(DocToken, DocUrl, null, DocSignature));
    }

    [Fact]
    public void Verify_AnEmptyForm_StillVerifiesTheUrlAlone()
    {
        var signature = TwilioSignatureVerifier.Compute("t", "https://h/p", new List<KeyValuePair<string, string>>());

        Assert.True(TwilioSignatureVerifier.Verify("t", "https://h/p", new List<KeyValuePair<string, string>>(), signature));
    }
}
