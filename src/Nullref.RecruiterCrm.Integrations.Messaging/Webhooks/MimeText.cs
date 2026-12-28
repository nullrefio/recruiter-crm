using System.Text;
using System.Text.RegularExpressions;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

/// <summary>
/// Pulls the first <c>text/plain</c> part out of a raw email (RFC 5322 / MIME), enough to show a recruiter what a prospect
/// replied. <b>Deliberately small</b>: headers are unfolded, <c>multipart/*</c> is walked to a depth of five, attachments are
/// skipped, and <c>base64</c> and <c>quoted-printable</c> are decoded with the part's charset (UTF-8 when it is missing or
/// unknown). HTML-only mail gives an empty string. It is not a general MIME parser and has never met real-world mail.
/// </summary>
/// <remarks>Never throws: any failure gives an empty string and the caller says the content was not readable.</remarks>
internal static class MimeText
{
    private const int MaxDepth = 5;

    private static readonly Regex ParameterPattern = new(
        @"(?<name>[A-Za-z0-9_-]+)\s*=\s*(?:""(?<quoted>[^""]*)""|(?<plain>[^;\s]+))",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string ExtractPlainText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        try
        {
            var normalised = raw.Replace("\r\n", "\n").Replace('\r', '\n');
            return ExtractPart(normalised, 0)?.Trim() ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static string? ExtractPart(string part, int depth)
    {
        if (depth > MaxDepth)
            return null;

        SplitHeaders(part, out var headers, out var body);

        if (headers.TryGetValue("content-disposition", out var disposition)
            && disposition.TrimStart().StartsWith("attachment", StringComparison.OrdinalIgnoreCase))
            return null;

        var contentType = headers.GetValueOrDefault("content-type") ?? "text/plain";
        var mediaType = contentType.Split(';')[0].Trim().ToLowerInvariant();

        if (mediaType.StartsWith("multipart/", StringComparison.Ordinal))
        {
            var boundary = Parameter(contentType, "boundary");
            if (string.IsNullOrEmpty(boundary))
                return null;

            foreach (var sub in SplitMultipart(body, boundary))
            {
                var text = ExtractPart(sub, depth + 1);
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }

            return null;
        }

        if (mediaType != "text/plain")
            return null;

        return Decode(body, headers.GetValueOrDefault("content-transfer-encoding"), Parameter(contentType, "charset"));
    }

    /// <summary>Splits at the first blank line and unfolds the header lines into a lower-case-name dictionary (first occurrence wins).</summary>
    private static void SplitHeaders(string part, out Dictionary<string, string> headers, out string body)
    {
        var parsed = new Dictionary<string, string>(StringComparer.Ordinal);
        headers = parsed;

        string head;
        if (part.StartsWith('\n'))
        {
            head = string.Empty;
            body = part[1..];
        }
        else
        {
            var split = part.IndexOf("\n\n", StringComparison.Ordinal);
            if (split < 0)
            {
                head = part;
                body = string.Empty;
            }
            else
            {
                head = part[..split];
                body = part[(split + 2)..];
            }
        }

        string? name = null;
        var value = new StringBuilder();

        void Flush()
        {
            if (name is not null)
                parsed.TryAdd(name, value.ToString().Trim());
            name = null;
            value.Clear();
        }

        foreach (var line in head.Split('\n'))
        {
            if (line.Length > 0 && (line[0] == ' ' || line[0] == '\t'))
            {
                value.Append(' ').Append(line.Trim());
                continue;
            }

            Flush();
            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;

            name = line[..colon].Trim().ToLowerInvariant();
            value.Append(line[(colon + 1)..].Trim());
        }

        Flush();
    }

    private static IEnumerable<string> SplitMultipart(string body, string boundary)
    {
        var open = "--" + boundary;
        var close = open + "--";
        var parts = new List<string>();
        StringBuilder? current = null;

        foreach (var line in body.Split('\n'))
        {
            var trimmed = line.TrimEnd();
            if (trimmed == close)
            {
                if (current is not null)
                    parts.Add(current.ToString());
                current = null;
                break;
            }

            if (trimmed == open)
            {
                if (current is not null)
                    parts.Add(current.ToString());
                current = new StringBuilder();
                continue;
            }

            current?.Append(line).Append('\n');
        }

        if (current is not null)
            parts.Add(current.ToString());

        return parts;
    }

    private static string? Parameter(string headerValue, string name)
    {
        var firstSemicolon = headerValue.IndexOf(';');
        if (firstSemicolon < 0)
            return null;

        foreach (Match match in ParameterPattern.Matches(headerValue[(firstSemicolon + 1)..]))
        {
            if (string.Equals(match.Groups["name"].Value, name, StringComparison.OrdinalIgnoreCase))
                return match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["plain"].Value;
        }

        return null;
    }

    private static string Decode(string body, string? transferEncoding, string? charset)
    {
        switch (transferEncoding?.Trim().ToLowerInvariant())
        {
            case "base64":
                {
                    var compact = new string(body.Where(c => !char.IsWhiteSpace(c)).ToArray());
                    return EncodingFor(charset).GetString(Convert.FromBase64String(compact));
                }

            case "quoted-printable":
                return EncodingFor(charset).GetString(QuotedPrintableBytes(body));

            default:
                // 7bit / 8bit / binary: the notification's JSON has already turned the bytes into text.
                return body;
        }
    }

    private static byte[] QuotedPrintableBytes(string text)
    {
        var bytes = new List<byte>(text.Length);
        var joined = text.Replace("=\n", string.Empty);

        for (var i = 0; i < joined.Length; i++)
        {
            var c = joined[i];
            if (c == '='
                && i + 2 < joined.Length
                && Uri.IsHexDigit(joined[i + 1])
                && Uri.IsHexDigit(joined[i + 2]))
            {
                bytes.Add(Convert.ToByte(joined.Substring(i + 1, 2), 16));
                i += 2;
            }
            else if (c < 128)
            {
                bytes.Add((byte)c);
            }
            else
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(c.ToString()));
            }
        }

        return bytes.ToArray();
    }

    private static Encoding EncodingFor(string? charset)
    {
        if (string.IsNullOrWhiteSpace(charset))
            return Encoding.UTF8;

        try
        {
            return Encoding.GetEncoding(charset.Trim());
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }
}
