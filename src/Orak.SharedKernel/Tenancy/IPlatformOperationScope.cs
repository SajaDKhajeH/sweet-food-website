namespace Orak.SharedKernel.Tenancy;

/// <summary>Lets provisioning and platform workers write platform-owned tables.</summary>
public interface IPlatformOperationScope
{
    bool IsActive { get; }

    IDisposable Begin();
}
