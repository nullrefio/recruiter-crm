using Ganss.Xss;

namespace Nullref.RecruiterCrm.Infrastructure;

public static class HtmlUtilityExtensions
{
    public static string HtmlSanitize(this string text, bool allowImages = false)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var sanitizer = BuildSanitizer(allowImages);

        return sanitizer.Sanitize(text);
    }

    public static string HtmlDocumentSanitize(this string text, bool allowImages = false)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var sanitizer = BuildSanitizer(allowImages);

        sanitizer.AllowedTags.Add("html");
        sanitizer.AllowedTags.Add("body");
        sanitizer.AllowedTags.Add("head");
        sanitizer.AllowedTags.Add("style");

        sanitizer.AllowedAttributes.Add("class");

        return sanitizer.SanitizeDocument(text);
    }

    private static HtmlSanitizer BuildSanitizer(bool allowImages)
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedAttributes.Remove("href");
        sanitizer.AllowedTags.Remove("a");
        sanitizer.AllowedTags.Remove("code");
        sanitizer.AllowedTags.Remove("script");
        sanitizer.AllowedTags.Remove("button");

        if (allowImages)
        {
            // allow base64 encoded images
            sanitizer.AllowedSchemes.Add("data");
        }
        else
        {
            sanitizer.AllowedAttributes.Remove("src");
            sanitizer.AllowedTags.Remove("img");
        }

        return sanitizer;
    }
}
