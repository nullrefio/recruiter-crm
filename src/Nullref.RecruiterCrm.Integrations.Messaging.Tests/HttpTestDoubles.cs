using System.Net;
using System.Text;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

/// <summary>
/// A hand-written <see cref="HttpMessageHandler"/>: answers with what the test set up and remembers every request it saw
/// (with its body already read, because the request content is disposed after the call).
/// </summary>
internal sealed class StubHttpHandler : HttpMessageHandler
{
    public sealed record Seen(HttpRequestMessage Request, string Body);

    public List<Seen> Requests { get; } = [];

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public string ResponseBody { get; set; } = "{}";

    public Dictionary<string, string> ResponseHeaders { get; } = [];

    /// <summary>When set, the call throws it instead of answering (a network failure).</summary>
    public Exception? Throw { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new Seen(request, body));

        if (Throw is not null)
            throw Throw;

        var response = new HttpResponseMessage(Status) { Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json") };
        foreach (var pair in ResponseHeaders)
            response.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
        return response;
    }
}

internal sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;

    public StubHttpClientFactory(HttpMessageHandler handler) => _handler = handler;

    public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
}

internal sealed class FakeSender : IMessageSender
{
    public FakeSender(string name) => Name = name;

    public string Name { get; }

    public List<OutboundMessage> Sent { get; } = [];

    public string FromAddress(ChannelConstants channel) => Name;

    public Task<SendResult> Send(OutboundMessage message)
    {
        Sent.Add(message);
        return Task.FromResult(SendResult.Success($"{Name}-1"));
    }
}
