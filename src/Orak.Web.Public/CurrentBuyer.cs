using Orak.Modules.Shop.Services;

namespace Orak.Web.Public;

/// <summary>
/// Who is signed in on this request, read once. A page that asks for it must not be kept by the page cache: the header,
/// which every page has, never does.
/// </summary>
public sealed class CurrentBuyer(BuyerSessions sessions, IHttpContextAccessor accessor)
{
    private SignedInBuyer? _buyer;
    private bool _isRead;

    public async Task<SignedInBuyer?> GetAsync(CancellationToken ct)
    {
        if (!_isRead)
        {
            _buyer = await sessions.FindAsync(BuyerCookies.Read(accessor.HttpContext!.Request, BuyerCookies.Session), ct);
            _isRead = true;
        }

        return _buyer;
    }
}
