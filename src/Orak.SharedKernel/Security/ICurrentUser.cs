namespace Orak.SharedKernel.Security;

public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsInRole(string role);
}
