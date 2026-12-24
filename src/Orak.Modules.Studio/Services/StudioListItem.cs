using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Services;

/// <summary>A line of a list of the CMS.</summary>
/// <param name="Detail">A second line, such as the service a work belongs to.</param>
/// <param name="Status">Null for a thing without a page of its own.</param>
/// <param name="IsShown">Whether visitors see it.</param>
/// <param name="ImageMediaId">Its cover.</param>
public sealed record StudioListItem(
    Guid Id, string Title, string? Detail, PublishStatus? Status, bool IsShown, Guid? ImageMediaId);
