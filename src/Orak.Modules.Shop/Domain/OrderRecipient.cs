namespace Orak.Modules.Shop.Domain;

/// <summary>Who gets the order and where; only <see cref="Services.CheckoutValidator"/> makes it from input.</summary>
internal sealed record OrderRecipient(
    string FullName, string Mobile, string Province, string City, string Address, string PostalCode, string? Note)
{
    /// <summary>Personal data stays out of logs.</summary>
    public override string ToString() => nameof(OrderRecipient);
}
