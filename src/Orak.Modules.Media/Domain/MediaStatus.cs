namespace Orak.Modules.Media.Domain;

internal enum MediaStatus
{
    /// <summary>Its files are being written. An upload that was interrupted stays here and is never shown.</summary>
    Processing = 1,

    Ready = 2,
}
