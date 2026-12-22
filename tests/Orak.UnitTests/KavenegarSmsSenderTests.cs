using System.Net;
using System.Text;
using System.Web;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Forms.Services;
using Orak.Modules.Forms.Sms;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;

namespace Orak.UnitTests;

[Trait("Feature", "F-FND-10")]
public sealed class KavenegarSmsSenderTests
{
    private const string Key = "Secret-Key-1";
    private const string Accepted = """{"return":{"status":200,"message":"ok"},"entries":[{"messageid":1}]}""";

    private static readonly SmsMessage Message =
        new("09121234567", "orak-order-paid", "SH-1", "https://parche.ir/order/abc", "پارچه\u200Cسرای  بزرگ رشت و حومه شعبه یک");

    [Fact]
    public async Task Send_FillsTheTemplateAsTheProviderWantsIt()
    {
        var handler = new Handler(() => Json(Accepted));

        (await Send(handler)).ShouldBeTrue();

        var (address, body) = handler.Requests.ShouldHaveSingleItem();
        address.ShouldBe($"https://api.kavenegar.com/v1/{Key}/verify/lookup.json");
        var form = HttpUtility.ParseQueryString(body);
        form.AllKeys.ShouldBe(["receptor", "template", "token", "token2", "token10"]);
        (form["receptor"], form["template"], form["token"], form["token2"])
            .ShouldBe(("09121234567", "orak-order-paid", "SH-1", "https://parche.ir/order/abc"));

        // At most four spaces.
        form["token10"].ShouldBe("پارچه\u200Cسرای بزرگ رشت و حومه");
    }

    [Fact]
    public async Task Send_ValuesWithSpaces_AreClosedUp()
    {
        var handler = new Handler(() => Json(Accepted));

        await Send(handler, new SmsMessage("09121234567", "t", "a b", " 12 34 "));

        var form = HttpUtility.ParseQueryString(handler.Requests.Single().Body);
        (form["token"], form["token2"], form["token10"]).ShouldBe(("ab", "1234", null));
    }

    [Theory]
    [InlineData("""{"return":{"status":418,"message":"credit"},"entries":null}""", 418)]
    [InlineData("""{"return":{"status":424,"message":"template"},"entries":null}""", 200)]
    [InlineData("<html>login</html>", 200)]
    [InlineData("", 502)]
    [InlineData("[]", 200)]
    [InlineData("""{"return":{"status":"x"}}""", 200)]
    public async Task Send_AnythingButAccepted_IsAFailureAndKeepsSecretsOutOfTheLog(string body, int status)
    {
        var logger = new RecordingLogger();

        (await Send(new Handler(() => Json(body, (HttpStatusCode)status)), logger: logger)).ShouldBeFalse();

        logger.Lines.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            l => l.ShouldNotContain(Key), l => l.ShouldNotContain("0912"), l => l.ShouldNotContain("SH-1"));
    }

    [Fact]
    public async Task Send_NoConnectionOrNoAnswer_IsAFailure()
    {
        (await Send(new Handler(() => throw new HttpRequestException("x")))).ShouldBeFalse();
        (await Send(new Handler(() => throw new TaskCanceledException("timeout")))).ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-FRM-06")]
    public void Outbox_WaitsLongerAfterEachAttempt() =>
        Enumerable.Range(1, OutboxDispatcher.MaxAttempts).Select(a => OutboxDispatcher.DelayAfter(a).TotalMinutes)
            .ShouldBe([1, 4, 16, 64, 256, 360, 360, 360]);

    private static async Task<bool> Send(Handler handler, SmsMessage? message = null, RecordingLogger? logger = null)
    {
        using var client = KavenegarSmsSender.CreateClient(handler);
        var options = Options.Create(new SmsOptions { Provider = SmsOptions.KavenegarProvider, ApiKey = Key });
        return (await new KavenegarSmsSender(client, options, logger ?? new RecordingLogger())
            .SendAsync(message ?? Message, TestContext.Current.CancellationToken)).IsSuccess;
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class Handler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Address, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.AbsoluteUri, await request.Content!.ReadAsStringAsync(cancellationToken)));
            return answer();
        }
    }

    private sealed class RecordingLogger : ILogger<KavenegarSmsSender>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception) + exception);
    }
}
