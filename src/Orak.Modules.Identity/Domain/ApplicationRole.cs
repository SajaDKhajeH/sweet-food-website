using Microsoft.AspNetCore.Identity;
using Orak.SharedKernel.Entities;

namespace Orak.Modules.Identity.Domain;

/// <summary>One of the roles in <see cref="SharedKernel.Security.Roles"/>.</summary>
public sealed class ApplicationRole : IdentityRole<Guid>, IAuditable
{
    private ApplicationRole()
    {
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    internal static ApplicationRole Create(string name) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = name,
    };
}
