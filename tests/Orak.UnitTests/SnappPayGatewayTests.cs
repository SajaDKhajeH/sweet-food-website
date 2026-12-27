using System.Net;
using System.Text;
using System.Text.Json;
using Orak.Modules.Shop.Payments;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-65")]
public sealed class SnappPayGatewayTests
{
    private const string Attempt = "sh7k2m9qab12cd34ef56";
    private const string Token = "TOKEN+1";
    private const string SignedIn = """{"access_token":"jwt-1","token_type":"Bearer","expires_in":3600}""";
    private const string Accepted = """{"successful":true,"response":{"transactionId":"x"}}""";

    private static readonly InstallmentCredentials Codes = new("shop-client", "client-secret", "shop-user", "p:ss+word");

    /// <summary>2.5 metres for 4,000,000 and two pieces for 500,000 each, 300,000 off, the post for 450,000: 5,150,000.</summary>
    private static readonly PaymentPurchase Purchase = new(
        Attempt,
        "09121234567",
        [new("p1", "Velvet - Red", "Velvet", 1, 4_000_000), new("p2", "Buttons", "Haberdashery", 2, 500_000)],
        300_000,
        450_000);

    private static readonly PaymentRequest Request =
        new(Codes.Write(), 5_150_000m, "SH-7K2M9Q", new Uri("https://parche.ir/checkout/return"), Purchase);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Start_SignsInAndSendsTheOrder()
    {
        var stub = Stub().On(
            "payment/v1/token",
            """{"successful":true,"response":{"paymentToken":"TOKEN+1","paymentPageUrl":"https://payment.snapppay.ir/pay?t=1"}}""");

        var start = await Gateway(stub).StartAsync(Request, Ct);

        start.ShouldBe(new PaymentStart(Attempt, new Uri("https://payment.snapppay.ir/pay?t=1"), Token));
        stub.Calls.Count.ShouldBe(2);
        var signIn = stub.Asked("oauth/token");
        signIn.Address.AbsoluteUri.ShouldBe("https://api.snapppay.ir/api/online/v1/oauth/token");
        signIn.Headers["Authorization"].ShouldBe($"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("shop-client:client-secret"))}");
        signIn.Body.ShouldBe("grant_type=password&scope=online-merchant&username=shop-user&password=p%3Ass%2Bword");

        var asked = stub.Asked("payment/v1/token");
        asked.Address.AbsoluteUri.ShouldBe("https://api.snapppay.ir/api/online/payment/v1/token");
        asked.Headers["Authorization"].ShouldBe("Bearer jwt-1");
        var sent = JsonDocument.Parse(asked.Body).RootElement;
        sent.GetProperty("amount").GetInt64().ShouldBe(5_150_000);
        sent.GetProperty("discountAmount").GetInt64().ShouldBe(300_000);
        sent.GetProperty("externalSourceAmount").GetInt64().ShouldBe(0);
        sent.GetProperty("mobile").GetString().ShouldBe("+989121234567");
        sent.GetProperty("paymentMethodTypeDto").GetString().ShouldBe("INSTALLMENT");
        sent.GetProperty("transactionId").GetString().ShouldBe(Attempt);
        sent.GetProperty("returnURL").GetString().ShouldBe($"https://parche.ir/checkout/return/{Attempt}");
        var cart = sent.GetProperty("cartList")[0];
        (cart.GetProperty("totalAmount").GetInt64(), cart.GetProperty("shippingAmount").GetInt64()).ShouldBe((5_450_000, 450_000));
        cart.GetProperty("cartItems").EnumerateArray()
            .Select(i => (i.GetProperty("name").GetString(), i.GetProperty("count").GetInt32(), i.GetProperty("amount").GetInt64()))
            .ShouldBe([("Velvet - Red", 1, 4_000_000), ("Buttons", 2, 500_000)]);
    }

    [Fact]
    public async Task Start_OfADeposit_SaysThatTheRestIsPaidElsewhere()
    {
        var stub = Stub().On("payment/v1/token", """{"successful":false}""");

        await Gateway(stub).StartAsync(Request with { AmountRial = 2_000_000 }, Ct);

        var sent = JsonDocument.Parse(stub.Asked("payment/v1/token").Body).RootElement;
        (sent.GetProperty("amount").GetInt64(), sent.GetProperty("externalSourceAmount").GetInt64()).ShouldBe((2_000_000, 3_150_000));
    }

    [Theory]
    [InlineData("""{"successful":false,"errorData":{"errorCode":1004,"message":"amount"}}""", 400)]
    [InlineData("""{"successful":true,"response":{"paymentToken":"t"}}""", 200)]
    [InlineData("""{"successful":true,"response":{"paymentToken":"t","paymentPageUrl":"javascript:alert(1)"}}""", 200)]
    [InlineData("""{"successful":true,"response":{"paymentToken":"t","paymentPageUrl":"http://payment.snapppay.ir/"}}""", 200)]
    [InlineData("<html>busy</html>", 502)]
    [InlineData("", 500)]
    [InlineData("[]", 200)]
    public async Task Start_AnythingButAccepted_IsNoPayment(string body, int status)
    {
        var stub = Stub().On("payment/v1/token", body, (HttpStatusCode)status);

        (await Gateway(stub).StartAsync(Request, Ct)).ShouldBeNull();

        stub.Calls.Count.ShouldBe(2, "a second try could make a second payment");
    }

    [Fact]
    public async Task RefusedSignIn_IsLoggedWithoutAnySecretOrNumber()
    {
        var log = new GatewayStub.Logger<SnappPayGateway>();
        var stub = new GatewayStub().On(
            "oauth/token", """{"error":"unauthorized","error_description":"shop-user p:ss+word"}""", HttpStatusCode.Unauthorized);

        (await Gateway(stub, log).StartAsync(Request, Ct)).ShouldBeNull();
        (await Verify(stub, log)).Outcome.ShouldBe(PaymentOutcome.Unknown);

        log.Lines.ShouldNotBeEmpty();
        foreach (var secret in new[] { "shop-client", "client-secret", "shop-user", "p:ss+word", "9121234567", Token })
        {
            log.Lines.ShouldAllBe(line => !line.Contains(secret, StringComparison.Ordinal));
        }

        $"{Request} {Purchase} {Codes} {Question()}".ShouldNotContain("secret");
        $"{Request} {Purchase} {Codes} {Question()}".ShouldNotContain("9121234567");
    }

    [Fact]
    public async Task Verify_AsksFirst_ThenVerifiesAndSettles()
    {
        var stub = Stub().On("status", Status("PENDING")).On("verify", Accepted).On("settle", Accepted);

        (await Verify(stub)).ShouldBe(new PaymentVerification(PaymentOutcome.Succeeded, Attempt));

        stub.Calls.Skip(1).Select(c => $"{c.Method} {c.Address.PathAndQuery}").ShouldBe(
        [
            "GET /api/online/payment/v1/status?paymentToken=TOKEN%2B1",
            "POST /api/online/payment/v1/verify",
            "POST /api/online/payment/v1/settle",
        ]);
        JsonDocument.Parse(stub.Asked("settle").Body).RootElement.GetProperty("paymentToken").GetString().ShouldBe(Token);
    }

    [Theory]
    [InlineData("VERIFY", "status settle")]
    [InlineData("SETTLE", "status")]
    public async Task Verify_AfterALostAnswer_GoesOnWhereItStopped(string status, string steps)
    {
        var stub = Stub().On("status", Status(status)).On("settle", Accepted);

        (await Verify(stub)).Outcome.ShouldBe(PaymentOutcome.Succeeded);

        string.Join(' ', stub.Calls.Skip(1).Select(c => c.Address.Segments[^1])).ShouldBe(steps);
    }

    [Theory]
    [InlineData("REVERT")]
    [InlineData("CANCEL")]
    public async Task Verify_GivenBack_IsNotPaid(string status) =>
        (await Verify(Stub().On("status", Status(status)))).ShouldBe(new PaymentVerification(PaymentOutcome.NotPaid));

    [Fact]
    public async Task Verify_AnyRefusalOrSilence_IsUnknown()
    {
        const string refused = """{"successful":false,"errorData":{"errorCode":1005}}""";
        (await Verify(Stub().On("status", refused))).Outcome.ShouldBe(PaymentOutcome.Unknown);
        (await Verify(Stub().On("status", Status("PENDING")).On("verify", refused))).Outcome.ShouldBe(PaymentOutcome.Unknown);
        (await Verify(Stub().On("status", Status("PENDING")).On("verify", Accepted).On("settle", refused))).Outcome
            .ShouldBe(PaymentOutcome.Unknown, "only a settled payment pays an order");
        (await Verify(Stub().On("status", Status("VERIFY")).On("settle", () => throw new TaskCanceledException()))).Outcome
            .ShouldBe(PaymentOutcome.Unknown);
        (await Verify(new GatewayStub().On("oauth/token", () => throw new HttpRequestException("x")))).Outcome.ShouldBe(PaymentOutcome.Unknown);
    }

    [Fact]
    public async Task Verify_BeforeTheBuyerCameBack_AsksNobody()
    {
        var stub = Stub();

        (await Gateway(stub).VerifyAsync(Question() with { ReturnData = null }, Ct)).Outcome.ShouldBe(PaymentOutcome.NotPaid);

        stub.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("OK", true)]
    [InlineData(null, true)]
    [InlineData("FAILED", false)]
    [InlineData("failed", false)]
    public void Return_IsKeptUnlessItSaysNo(string? state, bool isKept) =>
        (Gateway(Stub()).ReadReturn(Attempt, name => name == "state" ? state : null) is not null).ShouldBe(isKept);

    [Fact]
    public void Sandbox_HasANameOfItsOwn() => Gateway(Stub(), isSandbox: true).Name.ShouldNotBe(Gateway(Stub()).Name);

    private static string Status(string status) => $$$"""{"successful":true,"response":{"transactionId":"x","status":"{{{status}}}"}}""";

    private static PaymentQuestion Question() => new(Codes.Write(), Attempt, 5_150_000, Token, SnappPayGateway.Returned);

    private static GatewayStub Stub() => new GatewayStub().On("oauth/token", SignedIn);

    private static Task<PaymentVerification> Verify(GatewayStub stub, GatewayStub.Logger<SnappPayGateway>? log = null) =>
        Gateway(stub, log).VerifyAsync(Question(), Ct);

    private static SnappPayGateway Gateway(GatewayStub stub, GatewayStub.Logger<SnappPayGateway>? log = null, bool isSandbox = false) =>
        new(InstallmentHttp.CreateClient(stub), SnappPayGateway.RealHost, isSandbox, log ?? new GatewayStub.Logger<SnappPayGateway>());
}
