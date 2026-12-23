namespace Orak.Modules.Shop.Services;

/// <summary>
/// The buyer of a valid session. Only <see cref="BuyerSessions"/> makes one, so whoever has it may see what belongs to it.
/// </summary>
public sealed class SignedInBuyer
{
    internal SignedInBuyer(Guid id, string mobile)
    {
        Id = id;
        Mobile = mobile;
    }

    /// <summary>Canonical.</summary>
    public string Mobile { get; }

    internal Guid Id { get; }
}
