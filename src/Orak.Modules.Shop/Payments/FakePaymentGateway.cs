using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Orak.Modules.Shop.Payments;

/// <summary>
/// For development and tests: a page of our own, where one chooses how the payment ends. Kept in memory, so another
/// process, or this one after a restart, takes every payment for not made.
/// </summary>
/// <param name="method">Each one has a fake of its own.</param>
public sealed class FakePaymentGateway(OnlinePaymentMethod method = OnlinePaymentMethod.Card) : IPaymentGateway
{
    /// <summary>The page of the public app.</summary>
    public const string Path = "/checkout/fake-gateway";

    private readonly ConcurrentDictionary<string, Payment> _payments = new();

    public OnlinePaymentMethod Method => method;

    public string Name => method == OnlinePaymentMethod.Card ? "Fake" : $"Fake{method}";

    public string? ReferenceParameter => "reference";

    public bool NeedsPurchase => method != OnlinePaymentMethod.Card;

    /// <summary>What was told by <see cref="ReportDeliveryAsync"/>.</summary>
    public ConcurrentQueue<DeliveryReport> Deliveries { get; } = new();

    /// <summary>Whether it believes that goods arrived.</summary>
    public bool AcceptsDeliveries { get; set; } = true;

    public Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reference = RandomNumberGenerator.GetHexString(32, lowercase: true);
        _payments[reference] = new Payment(request.AmountRial, request.OrderCode, WithReference(request.ReturnUrl, reference), PaymentOutcome.NotPaid, request.Purchase);
        return Task.FromResult<PaymentStart?>(new PaymentStart(reference, WithReference(new Uri(request.ReturnUrl, Path), reference)));
    }

    public Task<PaymentVerification> VerifyAsync(PaymentQuestion question, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(question);
        var outcome = Find(question.Reference) is { } payment && payment.AmountRial == question.AmountRial
            ? payment.Outcome
            : PaymentOutcome.NotPaid;
        return Task.FromResult(new PaymentVerification(
            outcome, outcome == PaymentOutcome.Succeeded ? $"fake-{question.Reference[..8]}" : null));
    }

    public string? ReadReturn(string reference, Func<string, string?> field) => WantsDeliveryReport(null) ? reference : null;

    public bool WantsDeliveryReport(string? returnData) => method == OnlinePaymentMethod.Digipay;

    public Task<bool> ReportDeliveryAsync(DeliveryReport report, CancellationToken ct)
    {
        Deliveries.Enqueue(report);
        return Task.FromResult(AcceptsDeliveries);
    }

    public Payment? Find(string reference) => _payments.GetValueOrDefault(reference);

    /// <summary>What the gateway says about the payment from now on.</summary>
    public void Decide(string reference, PaymentOutcome outcome) =>
        _payments[reference] = _payments[reference] with { Outcome = outcome };

    private Uri WithReference(Uri address, string reference) => new($"{address.GetLeftPart(UriPartial.Path)}?{ReferenceParameter}={reference}");

    /// <param name="AmountRial">To pay.</param>
    /// <param name="OrderCode">What for.</param>
    /// <param name="ReturnUrl">With the reference.</param>
    /// <param name="Outcome">As chosen on the page.</param>
    /// <param name="Purchase">What it was told of the goods.</param>
    public sealed record Payment(decimal AmountRial, string OrderCode, Uri ReturnUrl, PaymentOutcome Outcome, PaymentPurchase? Purchase);
}
