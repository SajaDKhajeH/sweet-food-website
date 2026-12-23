using System.Security.Cryptography;
using System.Text;
using Orak.SharedKernel.Text;

namespace Orak.SharedKernel.Security;

/// <summary>
/// A random number that proves who holds a phone (ADR-0018): good for two minutes and five attempts, and only its hash
/// is kept. Safe to use from several requests at once.
/// </summary>
public sealed class OneTimeCode
{
    public const int Length = 6;

    /// <summary>Room for spaces around and between the digits.</summary>
    public const int InputMaxLength = 16;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    private const int MaxAttempts = 5;

    private readonly Lock _lock = new();
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    private readonly byte[] _hash;
    private readonly DateTimeOffset _endsAt;
    private int _attemptsLeft = MaxAttempts;
    private bool _passed;

    private OneTimeCode(string digits, DateTimeOffset now)
    {
        _hash = Hash(digits);
        _endsAt = now + Lifetime;
    }

    /// <returns>The code, and the digits to send, which it does not keep.</returns>
    public static (OneTimeCode Code, string Digits) Create(DateTimeOffset now)
    {
        var digits = RandomNumberGenerator.GetString("0123456789", Length);
        return (new OneTimeCode(digits, now), digits);
    }

    public TimeSpan TimeLeft(DateTimeOffset now) => _endsAt > now ? _endsAt - now : TimeSpan.Zero;

    /// <summary>Uses up one attempt, whatever the outcome. The right code goes on being right: a form may be sent twice.</summary>
    /// <param name="typed">As typed, Persian digits and spaces included.</param>
    /// <param name="now">The time.</param>
    public bool TryPass(string? typed, DateTimeOffset now)
    {
        var digits = typed is null || typed.Length > InputMaxLength
            ? string.Empty
            : string.Concat(PersianText.ToAsciiDigits(typed).Where(c => !char.IsWhiteSpace(c)));
        var isRight = CryptographicOperations.FixedTimeEquals(Hash(digits), _hash);
        lock (_lock)
        {
            if (_passed)
            {
                return isRight;
            }

            if (_attemptsLeft == 0 || now >= _endsAt)
            {
                return false;
            }

            _attemptsLeft--;
            return _passed = isRight;
        }
    }

    private byte[] Hash(string digits) => HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(digits));
}
