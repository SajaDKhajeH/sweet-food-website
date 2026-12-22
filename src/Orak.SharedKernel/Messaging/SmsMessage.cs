namespace Orak.SharedKernel.Messaging;

/// <summary>A message whose text the provider holds as a template and fills in (ADR-0017).</summary>
/// <param name="To">Canonical mobile number <c>09xxxxxxxxx</c>.</param>
/// <param name="Template">Its name at the provider; the texts are in SHOP.md §10 and SECURITY.md §2.</param>
/// <param name="Code">The first value of the template, without spaces.</param>
/// <param name="Value">The second one, without spaces.</param>
/// <param name="Name">A value that may have spaces.</param>
public sealed record SmsMessage(string To, string Template, string Code, string? Value = null, string? Name = null)
{
    /// <summary>Personal data and codes stay out of logs.</summary>
    public override string ToString() => $"{nameof(SmsMessage)} {Template}";
}
