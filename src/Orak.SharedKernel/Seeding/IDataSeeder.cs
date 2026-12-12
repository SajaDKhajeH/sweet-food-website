namespace Orak.SharedKernel.Seeding;

/// <summary>Reference data written by the CMS <c>seed</c> command rather than by migrations. Must be idempotent.</summary>
public interface IDataSeeder
{
    Task SeedAsync(CancellationToken ct);
}
