using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class SnsCertificateProviderTests : IDisposable
{
    private readonly SnsTestKit _kit = new();
    private readonly StubHttpHandler _handler = new();

    public void Dispose() => _kit.Dispose();

    private SnsCertificateProvider Provider() => new(NullLoggerFactory.Instance, new StubHttpClientFactory(_handler));

    [Fact]
    public async Task Get_ATrustedAddress_FetchesAndParsesThePemCertificate()
    {
        _handler.ResponseBody = _kit.Pem;

        var certificate = await Provider().Get(SnsTestKit.CertUrl);

        Assert.NotNull(certificate);
        Assert.Equal(_kit.Certificate.Thumbprint, certificate.Thumbprint);
        Assert.Equal(SnsTestKit.CertUrl, Assert.Single(_handler.Requests).Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task Get_TheSameAddressTwice_IsFetchedOnce()
    {
        _handler.ResponseBody = _kit.Pem;
        var provider = Provider();

        await provider.Get(SnsTestKit.CertUrl);
        await provider.Get(SnsTestKit.CertUrl);

        Assert.Single(_handler.Requests);
    }

    [Theory]
    [InlineData("http://sns.us-east-1.amazonaws.com/cert.pem")]
    [InlineData("https://evil.example.com/cert.pem")]
    [InlineData("https://sns.us-east-1.amazonaws.com/cert.txt")]
    [InlineData("")]
    public async Task Get_AnAddressThatIsNotTrusted_IsNeverFetched(string url)
    {
        _handler.ResponseBody = _kit.Pem;

        var certificate = await Provider().Get(url);

        Assert.Null(certificate);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Get_ANonSuccessAnswer_IsNull()
    {
        _handler.Status = System.Net.HttpStatusCode.NotFound;

        Assert.Null(await Provider().Get(SnsTestKit.CertUrl));
    }

    [Fact]
    public async Task Get_AnAnswerThatIsNotACertificate_IsNull()
    {
        _handler.ResponseBody = "<html>not a certificate</html>";

        Assert.Null(await Provider().Get(SnsTestKit.CertUrl));
    }

    [Fact]
    public async Task Get_ANetworkFailure_IsNullAndDoesNotThrow()
    {
        _handler.Throw = new HttpRequestException("boom");

        Assert.Null(await Provider().Get(SnsTestKit.CertUrl));
    }
}
