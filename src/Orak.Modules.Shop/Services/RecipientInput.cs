namespace Orak.Modules.Shop.Services;

/// <summary>Who gets a parcel and where, as typed.</summary>
public class RecipientInput
{
    public const int NameMaxLength = 100;
    public const int TextMaxLength = 500;
    public const int PostalCodeLength = 10;

    public string? FullName { get; set; }

    public string? Mobile { get; set; }

    public string? Province { get; set; }

    public string? City { get; set; }

    public string? Address { get; set; }

    public string? PostalCode { get; set; }
}
