namespace Orak.Web.Cms.Components.Shared;

/// <summary>What a state asks of the reader; the look of a <see cref="StatusChip"/>.</summary>
public enum StatusTone
{
    /// <summary>Finished, or not taking part any more: nothing to do.</summary>
    Off,

    /// <summary>Somebody else has to do something.</summary>
    Waiting,

    /// <summary>The reader has to do something.</summary>
    Action,

    /// <summary>Under way.</summary>
    Moving,

    /// <summary>As it should be.</summary>
    Done,

    /// <summary>Something went wrong or costs money.</summary>
    Problem,
}
