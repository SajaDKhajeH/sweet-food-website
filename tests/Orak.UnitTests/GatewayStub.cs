using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Orak.UnitTests;

/// <summary>The other side of a payment gateway: answers by the end of the path, and keeps what it was asked.</summary>
internal sealed class GatewayStub : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _answers = [];

    public List<Call> Calls { get; } = [];


    public GatewayStub On(string path, string body, HttpStatusCode status = HttpStatusCode.OK) =>
        On(path, () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    public GatewayStub On(string path, Func<HttpResponseMessage> answer)
    {
        _answers[path] = answer;
        return this;
    }

    public Call Asked(string path) => Calls.Single(c => c.Address.AbsolutePath.EndsWith(path, StringComparison.Ordinal));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(',', h.Value), StringComparer.OrdinalIgnoreCase);
        Calls.Add(new Call(request.Method, request.RequestUri!, headers, body));
        var known = _answers.Keys.SingleOrDefault(path => request.RequestUri!.AbsolutePath.EndsWith(path, StringComparison.Ordinal));
        return known is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : _answers[known]();
    }

    public sealed record Call(HttpMethod Method, Uri Address, Dictionary<string, string> Headers, string Body);

    public sealed class Logger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception) + exception);
    }
}
