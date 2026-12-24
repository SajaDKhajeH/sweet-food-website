using Orak.Modules.Shop.Domain;

namespace Orak.Modules.Shop.Services;

/// <summary>The garments the shop sews, by where they are.</summary>
public enum SewingQueue
{
    All = 0,

    /// <summary>Paid, but nothing was recorded yet.</summary>
    Waiting = 5,

    Cutting = SewingStage.Cutting,
    Sewing = SewingStage.Sewing,
    Fitting = SewingStage.Fitting,
    Ready = SewingStage.Ready,
}
