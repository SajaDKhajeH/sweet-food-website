using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>The media root. The hosts make it absolute, relative to their content root.</summary>
    [Required]
    public string Root { get; set; } = string.Empty;
}
