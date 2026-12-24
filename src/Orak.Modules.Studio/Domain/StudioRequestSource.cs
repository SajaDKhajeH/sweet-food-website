namespace Orak.Modules.Studio.Domain;

/// <summary>How a request came. Stored: append only.</summary>
public enum StudioRequestSource : byte
{
    Site = 1,
    Phone = 2,
    InPerson = 3,
    SocialNetwork = 4,
}
