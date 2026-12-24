using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>What a customer said, entered by the staff.</summary>
internal sealed class Testimonial : Entity, ITenantOwned, IPlaced
{
    public Guid TenantId { get; private set; }

    public string Author { get; private set; } = string.Empty;

    /// <summary>What for, such as the wedding of a year.</summary>
    public string? Occasion { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public bool IsShown { get; private set; }

    public int SortOrder { get; private set; }

    public string Label => Author;

    internal void Apply(string author, string? occasion, string body, bool isShown) =>
        (Author, Occasion, Body, IsShown) = (author, occasion, body, isShown);

    public void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
