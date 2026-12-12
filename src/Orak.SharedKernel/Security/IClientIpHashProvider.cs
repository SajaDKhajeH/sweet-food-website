namespace Orak.SharedKernel.Security;

public interface IClientIpHashProvider
{
    /// <returns>The <see cref="IpHash"/> of the client being served, or null when there is none.</returns>
    string? GetIpHash();
}
