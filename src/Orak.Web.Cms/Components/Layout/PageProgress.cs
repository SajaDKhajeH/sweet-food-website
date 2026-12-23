namespace Orak.Web.Cms.Components.Layout;

/// <summary>
/// Work that the whole page waits for, for the bar over it or the cover on it (<see cref="PageWait"/>). One per circuit.
/// </summary>
public sealed class PageProgress
{
    private int _running;
    private int _covering;

    public event Action? Changed;

    public bool IsRunning => _running > 0;

    /// <summary>Nothing on the page may be pressed.</summary>
    public bool IsCovered => _covering > 0;

    /// <param name="covers">Something is being changed, so nothing else may be started. Otherwise only new content comes.</param>
    /// <returns>To be disposed when the work is done, whatever came of it.</returns>
    public IDisposable Start(bool covers = false)
    {
        Count(1, covers);
        return new Work(this, covers);
    }

    private void Count(int change, bool covers)
    {
        var before = (IsRunning, IsCovered);
        _running += change;
        _covering += covers ? change : 0;
        if (before != (IsRunning, IsCovered))
        {
            Changed?.Invoke();
        }
    }

    private sealed class Work(PageProgress progress, bool covers) : IDisposable
    {
        private bool _isDone;

        public void Dispose()
        {
            if (!_isDone)
            {
                _isDone = true;
                progress.Count(-1, covers);
            }
        }
    }
}
