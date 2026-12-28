namespace Orak.Web.Cms.Components.Layout;

/// <summary>
/// How many orders or requests wait for the staff, for the number in the menu. The pages about them report what they have read
/// anyway; the menu itself does not read, because it shares the database context with them. One per circuit.
/// </summary>
public sealed class OpenWork
{
    public event Action? Changed;

    public int Count { get; private set; }

    /// <summary>Reviews that nobody has looked at yet.</summary>
    public int Reviews { get; private set; }

    public void Report(int count)
    {
        if (Count != count)
        {
            Count = count;
            Changed?.Invoke();
        }
    }

    public void ReportReviews(int count)
    {
        if (Reviews != count)
        {
            Reviews = count;
            Changed?.Invoke();
        }
    }
}
