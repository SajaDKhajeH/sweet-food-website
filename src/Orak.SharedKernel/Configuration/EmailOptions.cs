using System.ComponentModel.DataAnnotations;

namespace Orak.SharedKernel.Configuration;

/// <summary>SMTP settings; the provider is open (Q-21), so an empty host means "not configured".</summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public string? FromAddress { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }
}
