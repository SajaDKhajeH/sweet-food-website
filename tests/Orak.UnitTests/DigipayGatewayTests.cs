using System.Net;
using System.Text;
using System.Text.Json;
using Orak.Modules.Shop.Payments;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-66")]
public sealed class DigipayGatewayTests
{
    private const string Attempt = "sh7k2m9qab12cd34ef56";
    private const string SignedIn = """{"access_token":"jwt-1","token_type":"bearer"}""";
    private const string Returned = "13:987654";

    private static readonly InstallmentCredentials Codes = new("shop-client", "client-secret", "shop-user", "p:ss+word");

    private static readonly PaymentRequest Request = new(
        Codes.Write(),
        5_150_000m,
        "SH-7K2M9Q",
        new Uri("https://parche.ir/checkout/return"),
        new PaymentPurchase(Attempt, "09121234567", [new("p1", "Velvet - Red", "Velvet", 1, 4_700_000)], 0, 450_000));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false, "https://api.mydigipay.com/digipay/api/")]
    [InlineData(true, "https://uat.mydigipay.info/digipay/api/")]
    public async Task Start_SignsInAndAsksForATicket(bool isSandbox, string host)
    {
        var stub = Stub().On(
            "tickets/business", """{"result":{"status":0},"redirectUrl":"https://pay.mydigipay.com/t/1","ticket":"t1"}""");

        var start = await Gateway(stub, isSandbox: isSandbox).StartAsync(Request, Ct);

        start.ShouldBe(new PaymentStart(Attempt, new Uri("https://pay.mydigipay.com/t/1")));
        var signIn = stub.Asked("oauth/token");
        signIn.Address.AbsoluteUri.ShouldBe($"{host}oauth/token");
        signIn.Headers["Authorization"].ShouldBe($"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("shop-client:client-secret"))}");
        foreach (var part in new[] { "name=username", "shop-user", "name=password", "p:ss+word", "name=grant_type" })
        {
            signIn.Body.ShouldContain(part);
        }

        var asked = stub.Asked("tickets/business");
        asked.Address.AbsoluteUri.ShouldBe($"{host}tickets/business?type=11");
        (asked.Headers["Authorization"], asked.Headers["Agent"], asked.Headers["Digipay-Version"])
            .ShouldBe(("Bearer jwt-1", "WEB", "2022-02-02"));
        var sent = JsonDocument.Parse(asked.Body).RootElement;
        sent.GetProperty("amount").GetInt64().ShouldBe(5_150_000);
        sent.GetProperty("cellNumber").GetString().ShouldBe("09121234567");
        sent.GetProperty("providerId").GetString().ShouldBe(Attempt);
        sent.GetProperty("callbackUrl").GetString().ShouldBe($"https://parche.ir/checkout/return/{Attempt}");
        var basket = sent.GetProperty("basketDetailsDto");
        basket.GetProperty("basketId").GetString().ShouldBe(Attempt);
        basket.GetProperty("items")[0].GetProperty("productCode").GetString().ShouldBe("p1");
    }

    [Theory]
    [InlineData("""{"result":{"status":9012,"message":"x"}}""", 400)]
    [InlineData("""{"result":{"status":0}}""", 200)]
    [InlineData("""{"result":{"status":0},"redirectUrl":"javascript:alert(1)"}""", 200)]
    [InlineData("<html>busy</html>", 502)]
    [InlineData("", 500)]
    public async Task Start_AnythingButAccepted_IsNoPayment(string body, int status)
    {
        var log = new GatewayStub.Logger<DigipayGateway>();
        var stub = Stub().On("tickets/business", body, (HttpStatusCode)status);

        (await Gateway(stub, log).StartAsync(Request, Ct)).ShouldBeNull();

        stub.Calls.Count.ShouldBe(2, "a second try could make a second payment");
        foreach (var secret in new[] { "client-secret", "p:ss+word", "9121234567" })
        {
            log.Lines.ShouldAllBe(line => !line.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("SUCCESS", Attempt, "13", "987654", Returned)]
    [InlineData("SUCCESS", null, "0", "987654", "0:987654")]
    [InlineData("FAILURE", Attempt, "13", "987654", null)]
    [InlineData(null, Attempt, "13", "987654", null)]
    [InlineData("SUCCESS", "another", "13", "987654", null)]
    [InlineData("SUCCESS", Attempt, "77", "987654", null)]
    [InlineData("SUCCESS", Attempt, "13&x=1", "987654", null)]
    [InlineData("SUCCESS", Attempt, "13", "98/76?54", null)]
    [InlineData("SUCCESS", Attempt, "13", "", null)]
    [InlineData("SUCCESS", Attempt, null, null, null)]
    public void Return_KeepsOnlyWhatCanBeAskedAbout(string? result, string? provider, string? type, string? tracking, string? kept) =>
        Gateway(Stub()).ReadReturn(Attempt, name => name switch
        {
            "result" => result,
            "providerId" => provider,
            "type" => type,
            "trackingCode" => tracking,
            _ => null,
        }).ShouldBe(kept);

    [Fact]
    public async Task Verify_OfOurPurchaseAndAmount_Succeeds()
    {
        var stub = Stub().On("purchases/verify", Verified());

        (await Verify(stub)).ShouldBe(new PaymentVerification(PaymentOutcome.Succeeded, "987654"));

        var asked = stub.Asked("purchases/verify");
        asked.Address.Query.ShouldBe("?type=13");
        var sent = JsonDocument.Parse(asked.Body).RootElement;
        (sent.GetProperty("trackingCode").GetString(), sent.GetProperty("providerId").GetString()).ShouldBe(("987654", Attempt));
    }

    [Theory]
    [InlineData("""{"result":{"status":0},"providerId":"another","amount":5150000}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"result":{"status":0},"amount":5150000}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"result":{"status":0},"providerId":"sh7k2m9qab12cd34ef56","amount":1000}""", PaymentOutcome.Unknown)]
    [InlineData("""{"result":{"status":0},"providerId":"sh7k2m9qab12cd34ef56"}""", PaymentOutcome.Unknown)]
    [InlineData("""{"result":{"status":9000}}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"result":{"status":9003}}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"result":{"status":9007}}""", PaymentOutcome.NotPaid)]
    [InlineData("""{"result":{"status":9009}}""", PaymentOutcome.Unknown)]
    [InlineData("""{"result":{"status":9011}}""", PaymentOutcome.Unknown)]
    [InlineData("""{"result":{}}""", PaymentOutcome.Unknown)]
    [InlineData("<html>busy</html>", PaymentOutcome.Unknown)]
    public async Task Verify_AnythingElse_DoesNotPay(string body, PaymentOutcome expected) =>
        (await Verify(Stub().On("purchases/verify", body, HttpStatusCode.UnprocessableEntity))).ShouldBe(new PaymentVerification(expected));

    [Fact]
    public async Task Verify_WithoutATrackingCode_AsksNobody()
    {
        var stub = Stub();

        (await Gateway(stub).VerifyAsync(new PaymentQuestion(Codes.Write(), Attempt, 5_150_000), Ct)).Outcome.ShouldBe(PaymentOutcome.NotPaid);

        stub.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("13:1", true)]
    [InlineData("5:1", true)]
    [InlineData("0:1", false)]
    [InlineData("11:1", false)]
    [InlineData(null, false)]
    public void Delivery_IsReportedForWhatWasLent(string? returned, bool expected) =>
        Gateway(Stub()).WantsDeliveryReport(returned).ShouldBe(expected);

    [Fact]
    public async Task Delivery_IsToldWithTheInvoiceAndTheGoods()
    {
        var at = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
        var report = new DeliveryReport(Codes.Write(), Returned, "SH-7K2M9Q", at, ["p1"]);
        var stub = Stub().On("purchases/deliver", """{"result":{"status":0}}""");

        (await Gateway(stub).ReportDeliveryAsync(report, Ct)).ShouldBeTrue();

        var asked = stub.Asked("purchases/deliver");
        asked.Address.Query.ShouldBe("?type=13");
        var sent = JsonDocument.Parse(asked.Body).RootElement;
        sent.GetProperty("deliveryDate").GetInt64().ShouldBe(at.ToUnixTimeMilliseconds());
        (sent.GetProperty("invoiceNumber").GetString(), sent.GetProperty("trackingCode").GetString()).ShouldBe(("SH-7K2M9Q", "987654"));
        sent.GetProperty("products")[0].GetString().ShouldBe("p1");

        (await Gateway(Stub().On("purchases/deliver", """{"result":{"status":9012}}""")).ReportDeliveryAsync(report, Ct)).ShouldBeFalse();
        (await Gateway(new GatewayStub()).ReportDeliveryAsync(report, Ct)).ShouldBeFalse();
        $"{report}".ShouldNotContain("secret");
    }

    private static string Verified() => $$"""{"result":{"status":0},"trackingCode":"987654","providerId":"{{Attempt}}","amount":5150000}""";

    private static GatewayStub Stub() => new GatewayStub().On("oauth/token", SignedIn);

    private static Task<PaymentVerification> Verify(GatewayStub stub) =>
        Gateway(stub).VerifyAsync(new PaymentQuestion(Codes.Write(), Attempt, 5_150_000, ReturnData: Returned), Ct);

    private static DigipayGateway Gateway(GatewayStub stub, GatewayStub.Logger<DigipayGateway>? log = null, bool isSandbox = false) =>
        new(InstallmentHttp.CreateClient(stub), isSandbox, log ?? new GatewayStub.Logger<DigipayGateway>());
}
