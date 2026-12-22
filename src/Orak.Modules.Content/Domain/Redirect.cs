using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Content.Domain;

/// <summary>Leads the old address of a page to its new one. Both are decoded paths of the public site.</summary>
internal sealed class Redirect : Entity, ITenantOwned
{
    public const int PathMaxLength = 300;

    public const short Permanent = 301;

    private Redirect()
    {
    }

    public Guid TenantId { get; private set; }

    public string FromPath { get; private set; } = string.Empty;

    public string ToPath { get; private set; } = string.Empty;

    public short StatusCode { get; private set; } = Permanent;

    public static Redirect Between(string from, string to) => new() { FromPath = from, ToPath = to };

    public void LeadTo(string path) => ToPath = path;
}
