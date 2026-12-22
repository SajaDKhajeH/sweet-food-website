using System.Security.Cryptography;
using System.Text;

namespace Orak.Modules.Identity.Services;

/// <summary>
/// One attempt to reset a forgotten password, in memory only. A number without an account gets one too, which no code
/// can pass. Everything is read and written under its lock.
/// </summary>
internal sealed class PasswordResetFlow(string id, string mobile)
{
    private readonly Lock _lock = new();

    private byte[] _codeHash = [];
    private DateTimeOffset _codeEndsAt;
    private int _attemptsLeft;
    private Guid? _userId;
    private string? _securityStamp;
    private bool _passed;

    public string Id => id;

    public string Mobile => mobile;

    /// <summary>After this the flow is forgotten.</summary>
    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>Makes any earlier code of the flow worthless.</summary>
    /// <returns>The code; only its hash is kept.</returns>
    public string NewCode(DateTimeOffset now)
    {
        var code = RandomNumberGenerator.GetString("0123456789", PasswordResetFlows.CodeLength);
        lock (_lock)
        {
            _codeHash = Hash(code);
            _codeEndsAt = now + PasswordResetFlows.CodeLifetime;
            _attemptsLeft = PasswordResetFlows.MaxAttempts;
            _passed = false;
            EndsAt = now + PasswordResetFlows.FlowLifetime;
        }

        return code;
    }

    /// <summary>The account the code goes to, as it is now.</summary>
    public void BelongsTo(Guid userId, string? securityStamp)
    {
        lock (_lock)
        {
            _userId = userId;
            _securityStamp = securityStamp;
        }
    }

    public TimeSpan CodeTimeLeft(DateTimeOffset now)
    {
        lock (_lock)
        {
            return _codeEndsAt > now ? _codeEndsAt - now : TimeSpan.Zero;
        }
    }

    /// <summary>Uses up one attempt, whatever the outcome.</summary>
    public bool TryPass(string code, DateTimeOffset now)
    {
        lock (_lock)
        {
            // The same form sent twice.
            if (_passed)
            {
                return CryptographicOperations.FixedTimeEquals(Hash(code), _codeHash);
            }

            if (_attemptsLeft == 0 || now >= _codeEndsAt)
            {
                return false;
            }

            _attemptsLeft--;
            if (!CryptographicOperations.FixedTimeEquals(Hash(code), _codeHash) || _userId is null)
            {
                return false;
            }

            _passed = true;
            EndsAt = now + PasswordResetFlows.PasswordLifetime;
            return true;
        }
    }

    /// <returns>The account whose code was entered, and its security stamp when the code was sent; null before that.</returns>
    public (Guid UserId, string? SecurityStamp)? Passed()
    {
        lock (_lock)
        {
            return _passed && _userId is { } userId ? (userId, _securityStamp) : null;
        }
    }

    private byte[] Hash(string code) => HMACSHA256.HashData(Encoding.UTF8.GetBytes(id), Encoding.UTF8.GetBytes(code));
}
