using Orak.SharedKernel.Publishing;

namespace Orak.Modules.Studio.Domain;

/// <summary>A thing with a page of its own on the site.</summary>
internal interface IPublished : IPlaced
{
    /// <summary>Unique within the tenant; part of the public address.</summary>
    string Slug { get; }

    PublishStatus Status { get; }
}
