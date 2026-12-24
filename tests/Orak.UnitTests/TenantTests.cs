using Orak.Modules.Platform.Domain;
using Orak.SharedKernel.Results;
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
    [InlineData(TenantStatus.Active)]
    [InlineData(TenantStatus.Suspended)]
    [InlineData(TenantStatus.Archived)]
    public void Activate_AnyStatusButPendingSetup_IsRefusedAndChangesNothing(TenantStatus status)
    {
        var tenant = Tenant.Create("Sweet", "sweet", Vertical.Bakery).Value;

        // Set directly, so that ActivatedAt shows whether anything was changed.
        typeof(Tenant).GetProperty(nameof(Tenant.Status))!.SetValue(tenant, status);

        var result = tenant.Activate(Now);

        result.Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.invalid_transition");
        tenant.Status.ShouldBe(status);
        tenant.ActivatedAt.ShouldBeNull();
    }

    [Fact]
    public void Create_NameWithArabicYehAndKaf_StoresPersianLettersAndKeepsZwnj()
    {
        var tenant = Tenant.Create("\u0643\u064A\u200C\u0643", "sweet", Vertical.Bakery).Value;

        tenant.Name.ShouldBe("\u06A9\u06CC\u200C\u06A9");
    }

    [Theory]
    [InlineData("  ", "sweet", "platform.tenant.name_required")]
    [InlineData("Sweet", "not a slug", "platform.tenant.slug_invalid")]
    [InlineData("Sweet", "admin", "platform.tenant.slug_reserved")]
    public void Create_InvalidInput_ReturnsErrorCode(string name, string slug, string code) =>
        Tenant.Create(name, slug, Vertical.Bakery).Error.ShouldNotBeNull().Code.ShouldBe(code);

    [Theory]
    [InlineData("\u200C")]
    [InlineData("\u200D")]
    [InlineData("\u200B")]
    [InlineData("\u200E\u200F")]
    [InlineData("\u202B\u202C")]
    [InlineData(" \u200C \u200C ")]
    public void Create_NameWithoutLetterOrDigit_IsRefusedAsMissing(string name) =>
        Tenant.Create(name, "sweet", Vertical.Bakery)
            .Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.name_required");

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

    // DOMAIN-MODEL.md §3.1: every status by every change.
    [Theory]
    [Trait("Feature", "F-PLT-05")]
    [InlineData(TenantStatus.PendingSetup, TenantStatus.Suspended, TenantStatus.Archived, null)]
    [InlineData(TenantStatus.Active, TenantStatus.Suspended, TenantStatus.Archived, null)]
    [InlineData(TenantStatus.Suspended, null, TenantStatus.Archived, TenantStatus.Active)]
    [InlineData(TenantStatus.Archived, null, null, TenantStatus.Active)]
    public void StatusChanges_FromEveryStatus_AllowOnlyTheDefinedOnes(
        TenantStatus from, TenantStatus? suspended, TenantStatus? archived, TenantStatus? reactivated)
    {
        Outcome(from, t => t.Suspend("unpaid")).ShouldBe(suspended);
        Outcome(from, t => t.Archive()).ShouldBe(archived);
        Outcome(from, t => t.Reactivate()).ShouldBe(reactivated);
    }

    [Fact]
    [Trait("Feature", "F-PLT-05")]
    public void Reactivate_NeverActivated_ReturnsToSetupAndForgetsTheReason()
    {
        var tenant = Tenant.Create("Sweet", "sweet", Vertical.FabricShop).Value;
        tenant.Suspend("unpaid").IsSuccess.ShouldBeTrue();
        tenant.SuspendedReason.ShouldBe("unpaid");

        tenant.Reactivate().IsSuccess.ShouldBeTrue();

        tenant.Status.ShouldBe(TenantStatus.PendingSetup);
        tenant.SuspendedReason.ShouldBeNull();
    }

    [Fact]
    [Trait("Feature", "F-PLT-05")]
    public void ValidateReason_EmptyInvisibleOrTooLong_IsRefused()
    {
        Tenant.ValidateReason(null).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.reason_required");
        Tenant.ValidateReason(" \u200C ").Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.reason_required");
        Tenant.ValidateReason(new string('a', 501)).Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.reason_too_long");
        Tenant.ValidateReason(" unpaid ").Value.ShouldBe("unpaid");
    }

    [Fact]
    [Trait("Feature", "F-PLT-04")]
    public void Rename_InvalidName_KeepsTheOldOne()
    {
        var tenant = Tenant.Create("Sweet", "sweet", Vertical.FabricShop).Value;

        tenant.Rename(" ").Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.name_required");
        tenant.Name.ShouldBe("Sweet");
        tenant.Rename(" Salty ").IsSuccess.ShouldBeTrue();
        tenant.Name.ShouldBe("Salty");
    }

    // The status after the change, or null when it is refused, which must leave the tenant as it was.
    private static TenantStatus? Outcome(TenantStatus from, Func<Tenant, Result> change)
    {
        var tenant = Tenant.Create("Sweet", "sweet", Vertical.FabricShop).Value;
        if (from != TenantStatus.PendingSetup)
        {
            tenant.Activate(Now).IsSuccess.ShouldBeTrue();
        }

        if (from == TenantStatus.Suspended)
        {
            tenant.Suspend("unpaid").IsSuccess.ShouldBeTrue();
        }
        else if (from == TenantStatus.Archived)
        {
            tenant.Archive().IsSuccess.ShouldBeTrue();
        }

        tenant.Status.ShouldBe(from);
        var result = change(tenant);
        if (result.IsSuccess)
        {
            return tenant.Status;
        }

        result.Error.ShouldNotBeNull().Code.ShouldBe("platform.tenant.invalid_transition");
        tenant.Status.ShouldBe(from);
        return null;
    }
}
