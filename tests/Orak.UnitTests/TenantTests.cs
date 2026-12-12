using Orak.Modules.Platform.Domain;
using Orak.SharedKernel.Tenancy;

namespace Orak.UnitTests;

[Trait("Feature", "F-PLT-01")]
public sealed class TenantTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ValidInput_IsPendingSetupAndNormalized()
    {
        var tenant = Tenant.Create("  Sweet Bakery ", "Sweet-Bakery", Vertical.Bakery).Value;

        tenant.Name.ShouldBe("Sweet Bakery");
        tenant.Slug.ShouldBe("sweet-bakery");
        tenant.Vertical.ShouldBe(Vertical.Bakery);
        tenant.Status.ShouldBe(TenantStatus.PendingSetup);
        tenant.ActivatedAt.ShouldBeNull();
        tenant.SuspendedReason.ShouldBeNull();
    }

    [Fact]
    public void Activate_PendingSetup_SetsActivatedAtOnlyOnce()
    {
        var tenant = Tenant.Create("Sweet", "sweet", Vertical.CookingTeacher).Value;

        tenant.Activate(Now).IsSuccess.ShouldBeTrue();
        var second = tenant.Activate(Now.AddDays(1));

        second.Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.invalid_transition");
        tenant.Status.ShouldBe(TenantStatus.Active);
        tenant.ActivatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("  ", "sweet", "platform.tenant.name_required")]
    [InlineData("Sweet", "not a slug", "platform.tenant.slug_invalid")]
    [InlineData("Sweet", "admin", "platform.tenant.slug_reserved")]
    public void Create_InvalidInput_ReturnsErrorCode(string name, string slug, string code) =>
        Tenant.Create(name, slug, Vertical.Bakery).Error.ShouldNotBeNull().Code.ShouldBe(code);

    [Fact]
    public void Create_NameLength_AllowsTwoHundredAndRefusesMore()
    {
        Tenant.Create(new string('a', 200), "sweet", Vertical.Bakery).IsSuccess.ShouldBeTrue();
        Tenant.Create(new string('a', 201), "sweet", Vertical.Bakery)
            .Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.name_too_long");
    }

    [Fact]
    public void Create_UndefinedVertical_Throws() =>
        Should.Throw<ArgumentOutOfRangeException>(() => Tenant.Create("Sweet", "sweet", (Vertical)0));
}
