namespace Orak.Modules.Shop.Discounts;

/// <summary>The code of a cart and whether it counts.</summary>
/// <param name="Text">As stored, or as typed when there is no such code.</param>
/// <param name="Problem">Why it does not count.</param>
/// <param name="IsFreeShipping">It is for the shipping, not for the goods.</param>
/// <param name="MinToman">For <see cref="CodeProblem.BelowMinimum"/>: what the goods have to cost.</param>
/// <param name="MissingToman">What is missing for that.</param>
/// <param name="Id">The discount; null when there is no such code.</param>
public sealed record CartCode(
    string Text, CodeProblem Problem, bool IsFreeShipping = false, decimal MinToman = 0, decimal MissingToman = 0, Guid? Id = null)
{
    /// <summary>The cart can still change so that it counts; another code is worth typing otherwise.</summary>
    public bool CanStillCount => Problem is CodeProblem.None or CodeProblem.NotForGoods or CodeProblem.OnlyDiscounted
        or CodeProblem.BelowMinimum or CodeProblem.CartIsBetter;
}
