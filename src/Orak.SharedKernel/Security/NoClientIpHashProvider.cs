namespace Orak.SharedKernel.Security;

/// <summary>Default until a web host registers one that reads the request: there is no client.</summary>
public sealed class NoClientIpHashProvider : IClientIpHashProvider
{
    public string? GetIpHash() => null;
}
