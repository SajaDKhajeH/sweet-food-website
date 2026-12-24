using Orak.Modules.Studio.Services;

namespace Orak.Web.Public;

/// <param name="Film">The film.</param>
/// <param name="LinkToken">Of the private link.</param>
/// <param name="Mark">What stands over the picture: the number of the customer.</param>
internal sealed record PlayerModel(ViewingFilm Film, string LinkToken, string Mark);
