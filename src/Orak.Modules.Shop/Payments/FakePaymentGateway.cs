using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Orak.Modules.Shop.Payments;

/// <summary>
/// For development and tests: a page of our own, where one chooses how the payment ends. Kept in memory, so another
/// process, or this one after a restart, takes every payment for not made.
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    /// <summary>The page of the public app.</summary>
    public const string Path = "/checkout/fake-gateway";

    private readonly ConcurrentDictionary<string, Payment> _payments = new();

    public string Name => "Fake";

    public bool IsEnabled => true;

    public string ReferenceParameter => "reference";

    public Task<PaymentStart?> StartAsync(PaymentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reference = RandomNumberGenerator.GetHexString(32, lowercase: true);
        _payments[reference] = new Payment(request.AmountRial, request.OrderCode, WithReference(request.ReturnUrl, reference), PaymentOutcome.NotPaid);
        return Task.FromResult<PaymentStart?>(new PaymentStart(reference, WithReference(new Uri(request.ReturnUrl, Path), reference)));
    }

    public Task<PaymentVerification> VerifyAsync(string credentials, string reference, decimal amountRial, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var outcome = Find(reference) is { } payment && payment.AmountRial == amountRial ? payment.Outcome : PaymentOutcome.NotPaid;
        return Task.FromResult(new PaymentVerification(
            outcome, outcome == PaymentOutcome.Succeeded ? $"fake-{reference[..8]}" : null));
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
    public sealed record Payment(decimal AmountRial, string OrderCode, Uri ReturnUrl, PaymentOutcome Outcome);
}
