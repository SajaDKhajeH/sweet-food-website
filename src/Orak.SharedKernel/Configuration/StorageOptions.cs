using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    [Required]
    public string Root { get; set; } = string.Empty;
}
