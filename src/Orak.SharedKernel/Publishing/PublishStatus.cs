namespace Orak.SharedKernel.Publishing;

/// <summary>Of products, courses, categories and simple pages. Visitors see <see cref="Published"/> only.</summary>
public enum PublishStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3,
}
