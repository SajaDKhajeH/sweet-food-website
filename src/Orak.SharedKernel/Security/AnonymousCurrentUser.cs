namespace Orak.SharedKernel.Security;

/// <summary>Default until a host registers an authenticated implementation: no identity, no roles.</summary>
public sealed class AnonymousCurrentUser : ICurrentUser
{
    public Guid? UserId => null;

    public bool IsInRole(string role) => false;
}
