using Nullref.RecruiterCrm.Integrations.Messaging.Email;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

public class AwsSigV4Tests
{
    private static readonly DateTime Vanilla = new(2015, 8, 30, 12, 36, 0, DateTimeKind.Utc);
    private static readonly IReadOnlyDictionary<string, string> NoHeaders = new Dictionary<string, string>();

    /// <summary>
    /// AWS's published signature test suite, case "get-vanilla": GET / on host example.amazonaws.com, credentials
    /// AKIDEXAMPLE / wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY, 2015-08-30T12:36:00Z, us-east-1, service "service".
    /// <b>The expected signature is recalled from memory</b>, not copied from AWS. If this one test fails, check the value
    /// against AWS's documentation before suspecting <see cref="AwsSigV4"/>; the structural tests below do not depend on it.
    /// </summary>
    [Fact]
    public void Sign_MatchesTheAwsGetVanillaVector()
    {
        var signed = AwsSigV4.Sign(
            "GET",
            new Uri("https://example.amazonaws.com/"),
            NoHeaders,
            [],
            "AKIDEXAMPLE",
            "wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY",
            "us-east-1",
            "service",
            Vanilla);

        Assert.Equal("20150830T123600Z", signed.AmzDate);
        Assert.Equal(
            "AWS4-HMAC-SHA256 Credential=AKIDEXAMPLE/20150830/us-east-1/service/aws4_request, "
            + "SignedHeaders=host;x-amz-date, "
            + "Signature=5fa00fa31553b73ebf1942676e86291e8372ff2a2260956d9b8aae1d763fbf31",
            signed.Authorization);
    }

    [Fact]
    public void Sign_IsDeterministic()
    {
        var uri = new Uri("https://email.us-east-1.amazonaws.com/v2/email/outbound-emails");
        var headers = new Dictionary<string, string> { ["content-type"] = "application/json" };
        var body = "{\"a\":1}"u8.ToArray();

        var a = AwsSigV4.Sign("POST", uri, headers, body, "AKID", "secret", "us-east-1", "ses", Vanilla);
        var b = AwsSigV4.Sign("POST", uri, headers, body, "AKID", "secret", "us-east-1", "ses", Vanilla);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Sign_ChangesWithTheBodyTheKeyTheRegionAndTheTime()
    {
        var uri = new Uri("https://email.us-east-1.amazonaws.com/v2/email/outbound-emails");
        var baseline = AwsSigV4.Sign("POST", uri, NoHeaders, "a"u8.ToArray(), "AKID", "secret", "us-east-1", "ses", Vanilla).Authorization;

        Assert.NotEqual(baseline, AwsSigV4.Sign("POST", uri, NoHeaders, "b"u8.ToArray(), "AKID", "secret", "us-east-1", "ses", Vanilla).Authorization);
        Assert.NotEqual(baseline, AwsSigV4.Sign("POST", uri, NoHeaders, "a"u8.ToArray(), "AKID", "other", "us-east-1", "ses", Vanilla).Authorization);
        Assert.NotEqual(baseline, AwsSigV4.Sign("POST", uri, NoHeaders, "a"u8.ToArray(), "AKID", "secret", "us-west-2", "ses", Vanilla).Authorization);
        Assert.NotEqual(baseline, AwsSigV4.Sign("POST", uri, NoHeaders, "a"u8.ToArray(), "AKID", "secret", "us-east-1", "ses", Vanilla.AddSeconds(1)).Authorization);
    }

    [Fact]
    public void Sign_ListsEverySignedHeaderInSortedOrder()
    {
        var headers = new Dictionary<string, string>
        {
            ["x-amz-security-token"] = "token",
            ["Content-Type"] = "application/json",
        };

        var signed = AwsSigV4.Sign("POST", new Uri("https://email.us-east-1.amazonaws.com/v2/email/outbound-emails"), headers, [], "AKID", "secret", "us-east-1", "ses", Vanilla);

        Assert.Contains("SignedHeaders=content-type;host;x-amz-date;x-amz-security-token,", signed.Authorization);
        Assert.StartsWith("AWS4-HMAC-SHA256 Credential=AKID/20150830/us-east-1/ses/aws4_request,", signed.Authorization);
    }

    [Fact]
    public void Sign_TreatsAnUnspecifiedTimeAsUtc()
    {
        var uri = new Uri("https://example.amazonaws.com/");
        var utc = AwsSigV4.Sign("GET", uri, NoHeaders, [], "A", "s", "us-east-1", "service", Vanilla);
        var unspecified = AwsSigV4.Sign("GET", uri, NoHeaders, [], "A", "s", "us-east-1", "service", DateTime.SpecifyKind(Vanilla, DateTimeKind.Unspecified));

        Assert.Equal(utc, unspecified);
    }

    [Theory]
    [InlineData("abc-_.~123", "abc-_.~123")]
    [InlineData("a b", "a%20b")]
    [InlineData("a/b", "a%2Fb")]
    [InlineData("a+b=c&d", "a%2Bb%3Dc%26d")]
    [InlineData("é", "%C3%A9")]
    public void UriEncode_FollowsTheAwsRules(string input, string expected)
    {
        Assert.Equal(expected, AwsSigV4.UriEncode(input));
    }

    [Fact]
    public void CanonicalQuery_SortsByNameThenValueAndEncodes()
    {
        var query = AwsSigV4.CanonicalQuery(new Uri("https://example.amazonaws.com/?b=2&a=2&a=1&c=x%20y"));

        Assert.Equal("a=1&a=2&b=2&c=x%20y", query);
    }

    [Fact]
    public void CanonicalQuery_NoQuery_IsEmpty()
    {
        Assert.Equal(string.Empty, AwsSigV4.CanonicalQuery(new Uri("https://example.amazonaws.com/")));
    }

    [Theory]
    [InlineData("https://example.amazonaws.com", "/")]
    [InlineData("https://example.amazonaws.com/", "/")]
    [InlineData("https://email.us-east-1.amazonaws.com/v2/email/outbound-emails", "/v2/email/outbound-emails")]
    public void CanonicalPath_KeepsSlashesAndEncodesSegments(string url, string expected)
    {
        Assert.Equal(expected, AwsSigV4.CanonicalPath(new Uri(url)));
    }

    [Theory]
    [InlineData("https://example.amazonaws.com/", "example.amazonaws.com")]
    [InlineData("https://example.amazonaws.com:8443/", "example.amazonaws.com:8443")]
    [InlineData("http://localhost:5000/", "localhost:5000")]
    public void HostHeader_IncludesOnlyANonDefaultPort(string url, string expected)
    {
        Assert.Equal(expected, AwsSigV4.HostHeader(new Uri(url)));
    }
}
