namespace Orak.Modules.Shop.Services;

/// <summary>The part of the shop settings for one way to pay in instalments, as typed.</summary>
public sealed class InstallmentInput
{
    public bool IsOffered { get; set; }

    /// <summary>New codes: all four of them, or none to keep the stored ones, which are never read back.</summary>
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Whether codes are stored. Ignored when saving.</summary>
    public bool HasCredentials { get; set; }

    /// <summary>Whether this server has the gateway. Ignored when saving.</summary>
    public bool IsAvailable { get; set; }

    /// <summary>Forgets the stored codes.</summary>
    public bool RemoveCredentials { get; set; }
}
