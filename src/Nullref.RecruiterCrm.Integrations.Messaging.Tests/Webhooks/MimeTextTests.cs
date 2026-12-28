using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class MimeTextTests
{
    [Fact]
    public void ExtractPlainText_ASimpleMessage_GivesTheBody()
    {
        var raw = "From: a@example.com\r\nSubject: hi\r\n\r\nSTOP\r\n";

        Assert.Equal("STOP", MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_MultipartAlternative_PrefersThePlainPart()
    {
        var raw = "Content-Type: multipart/alternative; boundary=\"b1\"\r\n\r\n"
                  + "--b1\r\nContent-Type: text/plain; charset=utf-8\r\n\r\nPlain reply\r\n"
                  + "--b1\r\nContent-Type: text/html; charset=utf-8\r\n\r\n<p>Html reply</p>\r\n--b1--\r\n";

        Assert.Equal("Plain reply", MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_NestedMultipartWithAnAttachment_SkipsTheAttachment()
    {
        var raw = "Content-Type: multipart/mixed; boundary=outer\r\n\r\n"
                  + "--outer\r\nContent-Type: text/plain\r\nContent-Disposition: attachment; filename=\"cv.txt\"\r\n\r\nThis is the attachment\r\n"
                  + "--outer\r\nContent-Type: multipart/alternative; boundary=inner\r\n\r\n"
                  + "--inner\r\nContent-Type: text/plain\r\n\r\nThe real reply\r\n--inner--\r\n"
                  + "--outer--\r\n";

        Assert.Equal("The real reply", MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_QuotedPrintable_IsDecoded()
    {
        var raw = "Content-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: quoted-printable\r\n\r\nCaf=C3=A9 and a very long =\r\nsoft-wrapped line\r\n";

        Assert.Equal("Café and a very long soft-wrapped line", MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_Base64_IsDecoded()
    {
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Please unsubscribe me"));
        var raw = "Content-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n" + encoded + "\r\n";

        Assert.Equal("Please unsubscribe me", MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_AFoldedContentTypeHeader_StillFindsTheBoundary()
    {
        var raw = "Content-Type: multipart/alternative;\r\n boundary=\"fold\"\r\n\r\n--fold\r\nContent-Type: text/plain\r\n\r\nFolded\r\n--fold--\r\n";

        Assert.Equal("Folded", MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_HtmlOnly_IsEmpty()
    {
        var raw = "Content-Type: text/html\r\n\r\n<p>Only html</p>\r\n";

        Assert.Equal(string.Empty, MimeText.ExtractPlainText(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ExtractPlainText_Nothing_IsEmpty(string? raw)
    {
        Assert.Equal(string.Empty, MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_BrokenBase64_IsEmptyAndNeverThrows()
    {
        var raw = "Content-Type: text/plain\r\nContent-Transfer-Encoding: base64\r\n\r\n!!!!\r\n";

        Assert.Equal(string.Empty, MimeText.ExtractPlainText(raw));
    }

    [Fact]
    public void ExtractPlainText_DeeplyNestedMultipart_StopsAtTheDepthLimit()
    {
        var raw = "Content-Type: text/plain\r\n\r\nx";
        for (var i = 0; i < 20; i++)
            raw = $"Content-Type: multipart/mixed; boundary=b{i}\r\n\r\n--b{i}\r\n{raw}\r\n--b{i}--\r\n";

        Assert.Equal(string.Empty, MimeText.ExtractPlainText(raw));
    }
}
