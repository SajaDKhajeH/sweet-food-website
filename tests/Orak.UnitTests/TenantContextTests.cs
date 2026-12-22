using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.UnitTests;

public sealed class TenantContextTests
{
    private static readonly Guid TenantA = Guid.CreateVersion7();
    private static readonly Guid TenantB = Guid.CreateVersion7();

    [Fact]
    [Trait("Feature", "F-FND-04")]
    public void NewContext_IsUnresolved()
    {
        var context = new TenantContext();

        context.IsResolved.ShouldBeFalse();
        context.TenantId.ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-FND-04")]
    public void BeginScope_Disposed_RestoresUnresolved()
    {
        var context = new TenantContext();

        using (context.BeginScope(TenantA))
        {
            context.TenantId.ShouldBe(TenantA);
        }

        context.IsResolved.ShouldBeFalse();
    }

    [Fact]
    [Trait("Feature", "F-FND-04")]
    public void BeginScope_OtherTenantActive_Throws()
    {
        var context = new TenantContext();
        context.Set(new TenantInfo(TenantA, "a", "A", Vertical.Bakery, TenantStatus.Active, "orak-base"));

        Should.Throw<TenantIsolationException>(() => context.BeginScope(TenantB));
        context.TenantId.ShouldBe(TenantA);
    }

    [Fact]
    [Trait("Feature", "F-FND-04")]
    public void BeginScope_EmptyId_Throws() =>
        Should.Throw<ArgumentException>(() => new TenantContext().BeginScope(Guid.Empty));

    [Fact]
    [Trait("Feature", "F-FND-02")]
    public void Result_Failure_HasNoValue()
    {
        var result = Result.Failure<int>(new Error("test.thing.missing", "Error.Test"));

        result.IsSuccess.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => result.Value);
    }
}
