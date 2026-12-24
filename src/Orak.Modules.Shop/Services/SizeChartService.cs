using Microsoft.EntityFrameworkCore;
using Orak.Modules.Shop.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Auditing;
using Orak.SharedKernel.Authorization;
using Orak.SharedKernel.Caching;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;
using Orak.SharedKernel.Verticals;

namespace Orak.Modules.Shop.Services;

/// <summary>The size charts of a shop for clothing, as its staff edits them (SHOP.md §12).</summary>
public sealed class SizeChartService(
    OrakDbContext db, IPermissionGuard guard, IAuditService audit, ICacheInvalidationPublisher cache, TenantModules modules)
{
    /// <returns>All of them by name.</returns>
    public async Task<Result<IReadOnlyList<SizeChartItem>>> ListAsync(CancellationToken ct)
    {
        if (Refuse(Permission.EditCatalog) is { } refused)
        {
            return Result.Failure<IReadOnlyList<SizeChartItem>>(refused);
        }

        var charts = await db.Set<SizeChart>().AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Kind, c.RowsJson, Products = db.Set<ShopProduct>().Count(p => p.SizeChartId == c.Id) })
            .ToListAsync(ct);
        return Result.Success<IReadOnlyList<SizeChartItem>>(
            [.. charts.Select(c => new SizeChartItem(c.Id, c.Name, c.Kind, [.. SizeChartRow.ListFrom(c.RowsJson).Select(r => r.Size)], c.Products))]);
    }

    public async Task<Result<SizeChartInput>> GetAsync(Guid id, CancellationToken ct)
    {
        if (Refuse(Permission.EditCatalog) is { } refused)
        {
            return Result.Failure<SizeChartInput>(refused);
        }

        return await db.Set<SizeChart>().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } chart
            ? Result.Success(ToInput(chart))
            : Result.Failure<SizeChartInput>(ShopErrors.SizeChartNotFound);
    }

    /// <param name="id">Null for a new chart.</param>
    /// <param name="input">The form.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The id of the chart.</returns>
    public async Task<Result<Guid>> SaveAsync(Guid? id, SizeChartInput input, CancellationToken ct)
    {
        if (Refuse(Permission.EditCatalog) is { } refused)
        {
            return Result.Failure<Guid>(refused);
        }

        var fields = new CatalogFields();
        var name = fields.Name(input.Name, nameof(input.Name));
        if (name.Length > SizeChartInput.NameMaxLength)
        {
            fields.Fail(ShopErrors.TextTooLong, nameof(input.Name));
        }

        if (!Enum.IsDefined(input.Kind))
        {
            fields.Fail(ShopErrors.SizeChartKindRequired, nameof(input.Kind));
        }

        var note = fields.Text(input.Note, SizeChartInput.NoteMaxLength, nameof(input.Note));
        var rows = ReadRows(input, fields);
        if (fields.Error is { } error)
        {
            return Result.Failure<Guid>(error);
        }

        // The context may be as old as the circuit.
        db.ChangeTracker.Clear();
        SizeChart chart;
        if (id is null)
        {
            chart = new SizeChart();
            db.Add(chart);
        }
        else if (await db.Set<SizeChart>().SingleOrDefaultAsync(c => c.Id == id, ct) is not { } stored)
        {
            return Result.Failure<Guid>(ShopErrors.SizeChartNotFound);
        }
        else if (input.Version is null || !stored.RowVersion.AsSpan().SequenceEqual(input.Version))
        {
            return Result.Failure<Guid>(ShopErrors.SettingsConflict);
        }
        else
        {
            chart = stored;
        }

        if (await IsNameTakenAsync(name, chart.Id, ct))
        {
            return Result.Failure<Guid>(ShopErrors.SizeChartNameTaken.For(nameof(input.Name)));
        }

        chart.Apply(name, input.Kind, note, SizeChartRow.ToJson(SizeNames.InSequence(rows)));
        if (db.Entry(chart).State == EntityState.Unchanged)
        {
            return Result.Success(chart.Id);
        }

        audit.Record(new AuditEntry("SizeChart.Saved", nameof(SizeChart), chart.Id, new Dictionary<string, string> { ["name"] = chart.Name }));
        cache.Publish(CacheTags.Pages);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<Guid>(ShopErrors.SettingsConflict);
        }
        catch (DbUpdateException)
        {
            // Somebody else may have taken the name since that was checked.
            db.ChangeTracker.Clear();
            if (await IsNameTakenAsync(name, chart.Id, ct))
            {
                return Result.Failure<Guid>(ShopErrors.SizeChartNameTaken.For(nameof(input.Name)));
            }

            throw;
        }

        return Result.Success(chart.Id);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (Refuse(Permission.DeleteCatalog) is { } refused)
        {
            return Result.Failure(refused);
        }

        db.ChangeTracker.Clear();
        if (await db.Set<SizeChart>().SingleOrDefaultAsync(c => c.Id == id, ct) is not { } chart)
        {
            return Result.Failure(ShopErrors.SizeChartNotFound);
        }

        if (await IsUsedAsync(id, ct))
        {
            return Result.Failure(ShopErrors.SizeChartUsed);
        }

        db.Remove(chart);
        audit.Record(new AuditEntry("SizeChart.Deleted", nameof(SizeChart), id, new Dictionary<string, string> { ["name"] = chart.Name }));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ShopErrors.SettingsConflict);
        }
        catch (DbUpdateException)
        {
            // Somebody may have given it to a product since that was checked.
            db.ChangeTracker.Clear();
            if (await IsUsedAsync(id, ct))
            {
                return Result.Failure(ShopErrors.SizeChartUsed);
            }

            throw;
        }

        return Result.Success();
    }

    private static List<SizeChartRow> ReadRows(SizeChartInput input, CatalogFields fields)
    {
        var columns = MeasureValues.Known.Where(input.Measures.Contains).ToList();
        if (columns.Count == 0)
        {
            fields.Fail(ShopErrors.SizeChartEmpty, nameof(input.Measures));
        }

        if (input.Rows.Count is 0 or > SizeChartInput.MaxRows)
        {
            fields.Fail(input.Rows.Count == 0 ? ShopErrors.SizeChartEmpty : ShopErrors.TooManySizes, nameof(input.Rows));
            return [];
        }

        var rows = new List<SizeChartRow>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (i, row) in input.Rows.Index())
        {
            var size = SizeNames.Normalize(row.Size);
            if (!SizeNames.IsValid(size))
            {
                fields.Fail(ShopErrors.SizeNameInvalid, SizeChartInput.FieldOf(i));
            }
            else if (!names.Add(size))
            {
                fields.Fail(ShopErrors.SizeNameRepeated, SizeChartInput.FieldOf(i));
            }

            var values = new Dictionary<BodyMeasure, decimal>();
            foreach (var measure in columns)
            {
                var typed = row.Values.GetValueOrDefault(measure);
                if (string.IsNullOrWhiteSpace(typed))
                {
                    continue;
                }

                if (MeasureValues.TryRead(typed, out var value))
                {
                    values[measure] = value;
                }
                else
                {
                    fields.Fail(ShopErrors.MeasureInvalid, SizeChartInput.FieldOf(i, measure));
                }
            }

            if (values.Count == 0)
            {
                // Without a number the row says nothing.
                fields.Fail(ShopErrors.MeasureInvalid, SizeChartInput.FieldOf(i, columns.FirstOrDefault(BodyMeasure.Bust)));
            }

            rows.Add(new SizeChartRow(size, MeasureValues.Of(values)));
        }

        return rows;
    }

    private static SizeChartInput ToInput(SizeChart chart)
    {
        var rows = SizeChartRow.ListFrom(chart.RowsJson);
        return new SizeChartInput
        {
            Version = chart.RowVersion,
            Name = chart.Name,
            Kind = chart.Kind,
            Note = chart.Note,
            Measures = [.. MeasureValues.Known.Where(m => rows.Any(r => r.Measures[m] is not null))],
            Rows =
            [
                .. rows.Select(r => new SizeChartRowInput
                {
                    Size = r.Size,
                    Values = r.Measures.Items.ToDictionary(v => v.Key, string? (v) => PersianNumber.Format(v.Value)),
                }),
            ],
        };
    }

    private Error? Refuse(Permission permission) =>
        guard.Require(permission) is { IsSuccess: false } denied ? denied.Error!
        : modules.Lacks(VerticalModule.Clothing) ? ShopErrors.SizeChartNotFound
        : null;

    private Task<bool> IsNameTakenAsync(string name, Guid exceptId, CancellationToken ct) =>
        db.Set<SizeChart>().AnyAsync(c => c.Name == name && c.Id != exceptId, ct);

    private Task<bool> IsUsedAsync(Guid id, CancellationToken ct) => db.Set<ShopProduct>().AnyAsync(p => p.SizeChartId == id, ct);
}
