namespace Orak.Modules.Shop.StarterContent;

/// <summary>The shipping method a new shop begins with, not active.</summary>
internal sealed record ShippingMethodStarter(string Name, string Description)
{
    public static ShippingMethodStarter Read() => StarterResource.Read<ShippingMethodStarter>("shipping-method.json");
}
