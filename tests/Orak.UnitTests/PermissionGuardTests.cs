using Microsoft.Extensions.Logging;
using Orak.Modules.Identity.Services;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Security;

namespace Orak.UnitTests;

[Trait("Feature", "F-IDN-06")]
public sealed class PermissionGuardTests
{
    private const string Nobody = "nobody";

    private static readonly Guid UserId = Guid.Parse("0199b0c4-6a7e-7c11-9f52-3d1a5be0c901");

    // Written out by hand from SECURITY.md §3, never derived from Permissions: SuperAdmin, TenantOwner, TenantEditor.
    private static readonly (Permission Permission, bool SuperAdmin, bool Owner, bool Editor)[] Expected =
    [
        (Permission.ManagePlatform, true, false, false),
        (Permission.EnterTenantSupport, true, false, false),
        (Permission.ManageTenantUsers, false, true, false),
        (Permission.EditSiteSettings, false, true, false),
        (Permission.EditTheme, false, true, false),
        (Permission.EditMenus, false, true, true),
        (Permission.ManageDomains, false, true, false),
        (Permission.ViewSubscription, false, true, false),
        (Permission.EditPages, false, true, true),
        (Permission.PublishPages, false, true, true),
        (Permission.DeletePages, false, true, false),
        (Permission.EditMedia, false, true, true),
        (Permission.EditCatalog, false, true, true),
        (Permission.DeleteCatalog, false, true, false),
        (Permission.EditShopSettings, false, true, false),
        (Permission.EditDiscounts, false, true, false),
        (Permission.HandleOrders, false, true, true),
        (Permission.ModerateReviews, false, true, true),
        (Permission.CancelOrders, false, true, false),
        (Permission.HandleSubmissions, false, true, true),
        (Permission.DeleteSubmissions, false, true, false),
        (Permission.ReopenSubmissions, false, true, false),
        (Permission.ViewTenantAuditLog, false, true, false),
        (Permission.ViewSalesReports, false, true, false),
        (Permission.ViewBuyers, false, true, false),
        (Permission.ExportData, false, true, false),
        (Permission.ChangeManyPrices, false, true, false),
        (Permission.EditStudioSettings, false, true, false),
    ];

    public static TheoryData<Permission, string, bool> Matrix
    {
        get
        {
            var data = new TheoryData<Permission, string, bool>();
            foreach (var (permission, superAdmin, owner, editor) in Expected)
            {
                data.Add(permission, Roles.SuperAdmin, superAdmin);
                data.Add(permission, Roles.TenantOwner, owner);
                data.Add(permission, Roles.TenantEditor, editor);
                data.Add(permission, Nobody, false);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Require_EveryPermissionAndRole_FollowsTheMatrix(Permission permission, string role, bool allowed)
    {
        var logger = new RecordingLogger();
        var guard = new PermissionGuard(User(role), logger);

        var result = guard.Require(permission);

        result.IsSuccess.ShouldBe(allowed);
        if (allowed)
        {
            logger.Entries.ShouldBeEmpty();
        }
        else
        {
            var error = result.Error.ShouldNotBeNull();
            error.Code.ShouldBe("identity.access.denied");
            error.MessageKey.ShouldBe("Cms.Access.Denied");
            logger.Entries.ShouldHaveSingleItem().Level.ShouldBe(LogLevel.Warning);
        }
    }

    [Fact]
    public void Matrix_CoversEveryPermissionOnce() =>
        Expected.Select(e => e.Permission).ShouldBe(Enum.GetValues<Permission>(), ignoreOrder: true);

    [Fact]
    public void Require_Refused_LogsOnlyTheUserIdAndThePermission()
    {
        var logger = new RecordingLogger();

        new PermissionGuard(User(Roles.TenantEditor), logger).Require(Permission.DeletePages);

        var state = logger.Entries.ShouldHaveSingleItem().State;
        state.Keys.ShouldBe(["Permission", "UserId", "{OriginalFormat}"], ignoreOrder: true);
        state["Permission"].ShouldBe(Permission.DeletePages);
        state["UserId"].ShouldBe(UserId);
    }

    [Fact]
    public void Require_RefusedWithoutAUser_LogsNoUserId()
    {
        var logger = new RecordingLogger();

        new PermissionGuard(User(Nobody), logger).Require(Permission.EditPages);

        logger.Entries.ShouldHaveSingleItem().State["UserId"].ShouldBeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(999)]
    public void Require_UndefinedPermission_Throws(int value)
    {
        foreach (var role in new[] { Roles.SuperAdmin, Roles.TenantOwner, Roles.TenantEditor, Nobody })
        {
            var guard = new PermissionGuard(User(role), new RecordingLogger());

            Should.Throw<ArgumentOutOfRangeException>(() => guard.Require((Permission)value), role);
        }
    }

    private static FakeCurrentUser User(string role) =>
        role == Nobody ? new FakeCurrentUser(null, null) : new FakeCurrentUser(UserId, role);

    private sealed class FakeCurrentUser(Guid? userId, string? role) : ICurrentUser
    {
        public Guid? UserId => userId;

        public bool IsInRole(string candidate) => role is not null && candidate == role;
    }

    private sealed class RecordingLogger : ILogger<PermissionGuard>
    {
        public List<(LogLevel Level, Dictionary<string, object?> State)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, new((IEnumerable<KeyValuePair<string, object?>>)state!)));
    }
}
