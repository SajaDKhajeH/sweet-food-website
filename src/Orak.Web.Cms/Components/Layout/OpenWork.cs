namespace Orak.Web.Cms.Components.Layout;

/// <summary>
/// How many orders wait for the staff, for the number in the menu. The pages about orders report what they have read
/// anyway; the menu itself does not read, because it shares the database context with them. One per circuit.
/// </summary>
public sealed class OpenWork
{
    public event Action? Changed;

    public int Orders { get; private set; }

    public void Report(int orders)
    {
        if (Orders != orders)
        {
            Orders = orders;
            Changed?.Invoke();
        }
    }
}
