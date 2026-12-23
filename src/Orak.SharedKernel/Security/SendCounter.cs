namespace Orak.SharedKernel.Security;

/// <summary>Counts the messages that were sent, or other attempts, in the memory of this process: a restart forgets them (ADR-0018).</summary>
public sealed class SendCounter(TimeProvider clock)
{
    private readonly Dictionary<(string Key, TimeSpan Window), Queue<DateTimeOffset>> _sends = [];
    private readonly Lock _lock = new();

    /// <summary>Counts one more message in every budget, unless one of them is used up: then in none.</summary>
    public bool TryCount(params ReadOnlySpan<SendBudget> budgets)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            foreach (var (key, times) in _sends)
            {
                while (times.TryPeek(out var time) && time <= now - key.Window)
                {
                    times.Dequeue();
                }

                if (times.Count == 0)
                {
                    _sends.Remove(key);
                }
            }

            foreach (var budget in budgets)
            {
                if (_sends.TryGetValue((budget.Key, budget.Window), out var times) && times.Count >= budget.Limit)
                {
                    return false;
                }
            }

            foreach (var budget in budgets)
            {
                if (!_sends.TryGetValue((budget.Key, budget.Window), out var times))
                {
                    _sends[(budget.Key, budget.Window)] = times = new Queue<DateTimeOffset>();
                }

                times.Enqueue(now);
            }

            return true;
        }
    }
}
