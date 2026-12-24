using System.Reflection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Orak.Modules.Identity.Domain;
using Orak.Modules.Identity.Services;
using Orak.Persistence;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Provisioning;
using Orak.SharedKernel.Security;
using Orak.SharedKernel.Seeding;

namespace Orak.Modules.Identity;

public static class IdentityModuleRegistration
{
    internal const int PasswordMinLength = 10;

    // Bounds what an anonymous request can make the hasher process (SECURITY.md §4).
    internal const int PasswordMaxLength = 128;

    // Lockout, per account (SECURITY.md §2).
    internal const int MaxFailedAccessAttempts = 5;

    internal static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // How long a deactivation or suspension may take to end an open session (SECURITY.md §2).
    internal static readonly TimeSpan SessionCheckInterval = TimeSpan.FromMinutes(5);

    // OWASP Password Storage Cheat Sheet, PBKDF2-HMAC-SHA512 (SECURITY.md §2).
    internal const int PasswordHashIterations = 220_000;

    /// <summary>Scanned for this module's entity configurations.</summary>
    public static Assembly Assembly => typeof(IdentityModuleRegistration).Assembly;

    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        // Core services only: both hosts compose this module and the public one never handles auth (ADR-0004).
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = PasswordMinLength;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = MaxFailedAccessAttempts;
                options.Lockout.DefaultLockoutTimeSpan = LockoutDuration;
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<OrakDbContext>()
            .AddUserValidator<MobileUserValidator>()
            .AddPasswordValidator<PasswordPolicyValidator>();

        services.Configure<PasswordHasherOptions>(options => options.IterationCount = PasswordHashIterations);

        services.AddScoped<IDataSeeder, RoleSeeder>();
        services.AddScoped<SuperAdminCreator>();
        services.AddScoped<ITenantOwnerCreator, TenantOwnerCreator>();
        services.AddScoped<OperatorPasswordReset>();
        services.AddScoped<OwnerPasswordService>();
        services.AddScoped<IStaffNames, StaffNames>();
        services.AddScoped<IStaffDirectory, StaffDirectory>();

        // On the public host there is no current user, so it refuses everything.
        services.AddScoped<IPermissionGuard, PermissionGuard>();
        return services;
    }

    /// <summary>
    /// Cookie sign-in (SECURITY.md §2) and the authorization policies of pages (§3). For the CMS host only, after
    /// <see cref="AddIdentityModule"/>: the public host never handles authentication (ADR-0004).
    /// </summary>
    public static IServiceCollection AddIdentitySignIn(this IServiceCollection services)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        new IdentityBuilder(typeof(ApplicationUser), typeof(ApplicationRole), services)
            .AddSignInManager<OrakSignInManager>()
            .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>();

        services.AddHttpContextAccessor();
        services.AddScoped<CircuitUser>();
        services.Replace(ServiceDescriptor.Scoped<ICurrentUser, HttpCurrentUser>());
        services.AddScoped<CircuitSession>();
        services.AddSingleton<KnownDevices>();
        services.AddScoped<LoginService>();
        services.AddScoped<PasswordChangeService>();
        services.AddScoped<PlatformUserQueries>();
        services.AddScoped<TenantUserService>();
        services.AddScoped<OwnerMobileService>();
        services.AddScoped<AccountService>();
        services.AddSingleton<PasswordResetFlows>();
        services.AddSingleton<PasswordResetSender>();
        services.AddScoped<PasswordResetService>();

        services.AddAuthorization(options =>
        {
            foreach (var (policy, roles) in Permissions.PolicyRoles)
            {
                options.AddPolicy(policy, builder => builder.RequireAuthenticatedUser().RequireRole(roles));
            }
        });

        services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<TimeProvider>((options, timeProvider) => options.TimeProvider = timeProvider);
        services.ConfigureApplicationCookie(SessionCookie.Configure);
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = SessionCheckInterval);
        return services;
    }
}
