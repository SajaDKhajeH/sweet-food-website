namespace Orak.Modules.Studio.Services;

/// <summary>The form of somebody of the studio.</summary>
public sealed class TeamMemberInput
{
    public string? Name { get; set; }

    public string? Role { get; set; }

    public Guid? PhotoMediaId { get; set; }

    public bool IsShown { get; set; } = true;
}
