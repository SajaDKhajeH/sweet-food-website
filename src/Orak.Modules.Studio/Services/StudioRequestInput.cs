using Orak.Modules.Studio.Domain;

namespace Orak.Modules.Studio.Services;

/// <summary>The form of a request, on the site and in the CMS.</summary>
public sealed class StudioRequestInput
{
    public StudioRequestKind Kind { get; set; } = StudioRequestKind.Samples;

    public string? FullName { get; set; }

    public string? Mobile { get; set; }

    /// <summary>One that is published.</summary>
    public Guid? OfferingId { get; set; }

    public string? EventText { get; set; }

    public string? City { get; set; }

    public string? Message { get; set; }
}
