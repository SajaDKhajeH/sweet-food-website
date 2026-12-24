using Microsoft.EntityFrameworkCore;
using Orak.Modules.Studio.Domain;
using Orak.Persistence;
using Orak.SharedKernel.Publishing;
using Orak.SharedKernel.Results;

namespace Orak.Modules.Studio.Services;

internal static class StudioRequestValidator
{
    public static async Task<Result<StudioRequestValues>> ValidateAsync(OrakDbContext db, StudioRequestInput input, CancellationToken ct)
    {
        var fields = new StudioFields();
        fields.Choice(input.Kind, nameof(input.Kind));
        var name = fields.Required(input.FullName, StudioText.ShortMaxLength, nameof(input.FullName));
        var mobile = fields.Mobile(input.Mobile, nameof(input.Mobile));
        var offering = input.OfferingId is { } id
            ? await db.Set<Offering>().Where(o => o.Id == id && o.Status == PublishStatus.Published)
                .Select(o => new { o.Id, o.Title }).SingleOrDefaultAsync(ct)
            : null;
        if (input.OfferingId is not null && offering is null)
        {
            fields.Fail(StudioErrors.ChoiceInvalid, nameof(input.OfferingId));
        }

        var values = new StudioRequestValues(
            input.Kind,
            name,
            mobile,
            offering?.Id,
            offering?.Title,
            fields.Text(input.EventText, StudioText.ShortMaxLength, nameof(input.EventText)),
            fields.Text(input.City, StudioText.ShortMaxLength, nameof(input.City)),
            fields.Text(input.Message, StudioText.LongTextMaxLength, nameof(input.Message)));
        return fields.Error is { } error ? Result.Failure<StudioRequestValues>(error) : Result.Success(values);
    }
}
