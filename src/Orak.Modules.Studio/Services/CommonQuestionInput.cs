namespace Orak.Modules.Studio.Services;

/// <summary>The form of a common question.</summary>
public sealed class CommonQuestionInput
{
    public string? Question { get; set; }

    public string? Answer { get; set; }

    public bool IsShown { get; set; } = true;
}
