using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Domain;

/// <summary>Subscription tier. Limit keys are validated by plan management (F-SUB-01).</summary>
internal sealed class Plan : Entity, IPlatformOwned
{
    internal const int CodeMaxLength = 200;
    internal const int NameMaxLength = 200;

    private Plan()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public string LimitsJson { get; private set; } = string.Empty;

    internal static Plan Create(string code, string name, string limitsJson, bool isActive = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(limitsJson);

        return new Plan { Code = code, Name = name, LimitsJson = limitsJson, IsActive = isActive };
    }
}
