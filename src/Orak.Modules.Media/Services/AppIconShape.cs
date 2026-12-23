namespace Orak.Modules.Media.Services;

public enum AppIconShape
{
    /// <summary>Shown as it is, with its own round corners.</summary>
    Rounded,

    /// <summary>The phone rounds the corners. Nothing in it is transparent, which an iPhone would paint black.</summary>
    Square,

    /// <summary>The phone cuts out any shape that holds the circle in the middle, which is four fifths wide.</summary>
    Maskable,
}
