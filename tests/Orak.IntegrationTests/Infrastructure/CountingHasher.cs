using Microsoft.AspNetCore.Identity;
using Orak.Modules.Identity.Domain;

namespace Orak.IntegrationTests.Infrastructure;

/// <summary>The real hasher, counting what it is asked to do.</summary>
internal sealed class CountingHasher : IPasswordHasher<ApplicationUser>
{
    private readonly PasswordHasher<ApplicationUser> _inner = new();

    public int Calls { get; set; }

    /// <summary>Runs once, right after the next password check: between it and whatever follows.</summary>
    public Action? AfterVerify { get; set; }

    public string HashPassword(ApplicationUser user, string password)
    {
        Calls++;
        return _inner.HashPassword(user, password);
    }

    public PasswordVerificationResult VerifyHashedPassword(
        ApplicationUser user,
        string hashedPassword,
        string providedPassword)
    {
        Calls++;
        var result = _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        var after = AfterVerify;
        AfterVerify = null;
        after?.Invoke();
        return result;
    }
}
