using Orak.Modules.Studio.Services;

namespace Orak.Web.Public;

/// <param name="Items">In their order.</param>
/// <param name="LeadsWithLarge">The first one takes more room than the others.</param>
internal sealed record WorksModel(IReadOnlyList<WorkCard> Items, bool LeadsWithLarge = false);
