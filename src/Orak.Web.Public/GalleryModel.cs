using Orak.Modules.Media.Services;

namespace Orak.Web.Public;

/// <summary>The pictures of a product.</summary>
/// <param name="Images">At least one; the first is the one to see at once.</param>
/// <param name="Name">Of the product.</param>
internal sealed record GalleryModel(IReadOnlyList<MediaImage> Images, string Name);
