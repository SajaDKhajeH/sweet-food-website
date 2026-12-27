using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Orak.Modules.Shop.Payments;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-07")]
public sealed class ZarinpalPaymentGatewayTests
{
    private const string Merchant = "11111111-2222-3333-4444-555555555555";
    private const string Authority = "A00000000000000000000000000217885159";

    private static readonly PaymentRequest Request =
        new(Merchant, 1_250_000m, "SH-1", new Uri("https://parche.ir/checkout/return"));

    [Theory]
    [InlineData(false, "https://payment.zarinpal.com")]
    [InlineData(true, "https://sandbox.zarinpal.com")]
    public async Task Start_AsksInRialAndSendsTheBuyerToThePageOfTheGateway(bool isSandbox, string host)
    {
        var handler = new Handler(() => Json($$"""{"data":{"code":100,"message":"Success","authority":"{{Authority}}","fee":0},"errors":[]}"""));

        var start = await Gateway(handler, isSandbox: isSandbox).StartAsync(Request, TestContext.Current.CancellationToken);

        start.ShouldBe(new PaymentStart(Authority, new Uri($"{host}/pg/StartPay/{Authority}")));
        var (address, body) = handler.Requests.ShouldHaveSingleItem();
        address.ShouldBe($"{host}/pg/v4/payment/request.json");
        var sent = JsonDocument.Parse(body).RootElement;
        sent.GetProperty("merchant_id").GetString().ShouldBe(Merchant);
        sent.GetProperty("amount").GetRawText().ShouldBe("1250000");
        sent.GetProperty("currency").GetString().ShouldBe("IRR");
        sent.GetProperty("callback_url").GetString().ShouldBe("https://parche.ir/checkout/return");
        sent.GetProperty("description").GetString().ShouldBe("SH-1");
    }

    [Theory]
    [InlineData("""{"data":[],"errors":{"code":-9,"message":"validation","validations":[]}}""", 422)]
    [InlineData("""{"data":{"code":100,"authority":""},"errors":[]}""", 200)]
    [InlineData("""{"data":{"code":100},"errors":[]}""", 200)]
    [InlineData("""{"data":[],"errors":[]}""", 200)]
    [InlineData("<html>busy</html>", 200)]
    [InlineData("", 502)]
    [InlineData("[]", 200)]
    public async Task Start_AnythingButAccepted_IsNoPaymentAndKeepsTheMerchantOutOfTheLog(string body, int status)
    {
        var logger = new RecordingLogger();
        var handler = new Handler(() => Json(body, (HttpStatusCode)status));

        (await Gateway(handler, logger).StartAsync(Request, TestContext.Current.CancellationToken)).ShouldBeNull();

        handler.Requests.Count.ShouldBe(1, "a second try could make a second payment");
        logger.Lines.ShouldHaveSingleItem().ShouldNotContain(Merchant);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(101)]
    public async Task Verify_PaidNowOrVerifiedBefore_Succeeds(int code)
    {
        var handler = new Handler(() => Json($$"""{"data":{"code":{{code}},"message":"Paid","ref_id":201,"fee":0},"errors":[]}"""));

        (await Verify(handler)).ShouldBe(new PaymentVerification(PaymentOutcome.Succeeded, "201"));

        var (address, body) = handler.Requests.ShouldHaveSingleItem();
        address.ShouldBe("https://payment.zarinpal.com/pg/v4/payment/verify.json");
        var sent = JsonDocument.Parse(body).RootElement;
        sent.GetProperty("authority").GetString().ShouldBe(Authority);
        sent.GetProperty("amount").GetRawText().ShouldBe("1250000");
    }

    [Theory]
    [InlineData("""{"data":[],"errors":{"code":-51,"message":"not paid"}}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"data":[],"errors":{"code":"-51","message":"not paid"}}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"data":[],"errors":{"code":-50,"message":"other amount"}}""", PaymentOutcome.Unknown)]
    [InlineData("""{"data":[],"errors":{"code":-54,"message":"authority"}}""", PaymentOutcome.Unknown)]
    [InlineData("""{"data":[],"errors":{"code":-10,"message":"merchant"}}""", PaymentOutcome.Unknown)]
    [InlineData("""{"data":[],"errors":[]}""", PaymentOutcome.Unknown)]
    [InlineData("<html>busy</html>", PaymentOutcome.Unknown)]
    public async Task Verify_OnlyAClearNo_CountsAsNotPaid(string body, PaymentOutcome expected) =>
        (await Verify(new Handler(() => Json(body, HttpStatusCode.UnprocessableEntity)))).ShouldBe(new PaymentVerification(expected));

    [Fact]
    public async Task NoConnectionOrNoAnswer_IsAResultAndNotAnException()
    {
        foreach (var failure in new Exception[] { new HttpRequestException("x"), new TaskCanceledException("timeout") })
        {
            var handler = new Handler(() => throw failure);
            (await Gateway(handler).StartAsync(Request, TestContext.Current.CancellationToken)).ShouldBeNull();
            (await Verify(handler)).Outcome.ShouldBe(PaymentOutcome.Unknown);
        }
    }

    [Fact]
    public async Task AnswerInAnUnknownCharacterSet_IsAResultAndNotAnException()
    {
        var handler = new Handler(() =>
        {
            var content = new ByteArrayContent("{}"u8.ToArray());
            content.Headers.TryAddWithoutValidation("Content-Type", "application/json; charset=no-such-set");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

        (await Gateway(handler).StartAsync(Request, TestContext.Current.CancellationToken)).ShouldBeNull();
        (await Verify(handler)).Outcome.ShouldBe(PaymentOutcome.Unknown);
    }

    [Fact]
    public void Sandbox_HasANameOfItsOwn() =>
        Gateway(new Handler(() => Json("")), isSandbox: true).Name.ShouldNotBe(Gateway(new Handler(() => Json(""))).Name);

    private static Task<PaymentVerification> Verify(Handler handler) =>
        Gateway(handler).VerifyAsync(new PaymentQuestion(Merchant, Authority, 1_250_000m), TestContext.Current.CancellationToken);

    private static ZarinpalPaymentGateway Gateway(Handler handler, RecordingLogger? logger = null, bool isSandbox = false) =>
        new(ZarinpalPaymentGateway.CreateClient(handler), isSandbox, logger ?? new RecordingLogger());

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

    private sealed class RecordingLogger : ILogger<ZarinpalPaymentGateway>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception) + exception);
    }
}
