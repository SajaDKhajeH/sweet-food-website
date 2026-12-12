using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class MediaOptions
{
    public const string Section = "Media";

    [Range(1, 100)]
    public int MaxUploadMb { get; set; } = 10;
}
