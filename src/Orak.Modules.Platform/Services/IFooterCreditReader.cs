namespace Orak.Modules.Platform.Services;

public interface IFooterCreditReader
{
    /// <returns>Null as long as the SuperAdmin has not chosen anything; the site then says its default.</returns>
    Task<FooterCredit?> FindAsync(CancellationToken ct);
}
