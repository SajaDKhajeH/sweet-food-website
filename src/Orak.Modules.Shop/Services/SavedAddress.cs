namespace Orak.Modules.Shop.Services;

/// <summary>An address of a buyer who is signed in.</summary>
public sealed record SavedAddress(
    Guid Id, string FullName, string Mobile, string Province, string City, string Address, string PostalCode)
{
    /// <summary>Personal data stays out of logs.</summary>
    public override string ToString() => nameof(SavedAddress);

    public RecipientInput ToInput() => new()
    {
        FullName = FullName,
        Mobile = Mobile,
        Province = Province,
        City = City,
        Address = Address,
        PostalCode = PostalCode,
    };
}
