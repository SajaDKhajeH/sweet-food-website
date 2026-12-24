using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Studio.Domain;

/// <summary>A question that customers often ask, with its answer.</summary>
internal sealed class CommonQuestion : Entity, ITenantOwned, IPlaced
{
    public Guid TenantId { get; private set; }

    public string Question { get; private set; } = string.Empty;

    public string Answer { get; private set; } = string.Empty;

    public bool IsShown { get; private set; }

    public int SortOrder { get; private set; }

    public string Label => Question;

    internal void Apply(string question, string answer, bool isShown) =>
        (Question, Answer, IsShown) = (question, answer, isShown);

    public void PlaceAt(int sortOrder) => SortOrder = sortOrder;
}
