namespace Orak.Modules.Studio.Services;

/// <summary>The form of what a customer said.</summary>
public sealed class TestimonialInput
{
    public string? Author { get; set; }

    public string? Occasion { get; set; }

    public string? Body { get; set; }

    public bool IsShown { get; set; } = true;
}
