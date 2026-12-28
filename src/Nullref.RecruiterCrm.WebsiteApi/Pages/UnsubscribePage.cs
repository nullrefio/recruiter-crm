using System.Net;

namespace Nullref.RecruiterCrm.WebsiteApi.Pages;

/// <summary>
/// The two tiny HTML pages behind <c>/unsubscribe/{token}</c>: the confirmation the link opens and the thank-you after the post.
/// Deliberately unstyled and script-free (the response carries a Content-Security-Policy that allows neither), and both say exactly
/// what the service model says, which is the same for every token.
/// </summary>
public static class UnsubscribePage
{
    /// <summary>The page a mail client or a person opens: the service's message and a button that posts back to the same address.</summary>
    public static string Confirm(string message, string token)
        => Document(
            $"<p>{Encode(message)}</p>" +
            $"<form method=\"post\" action=\"/unsubscribe/{Uri.EscapeDataString(token)}\">" +
            "<button type=\"submit\">Unsubscribe</button>" +
            "</form>");

    /// <summary>The page after the post.</summary>
    public static string Done(string message)
        => Document($"<p>{Encode(message)}</p>");

    private static string Document(string body)
        => "<!DOCTYPE html>" +
           "<html lang=\"en\"><head><meta charset=\"utf-8\">" +
           "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
           "<meta name=\"robots\" content=\"noindex, nofollow\">" +
           "<title>Unsubscribe</title></head>" +
           $"<body><h1>Unsubscribe</h1>{body}</body></html>";

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
