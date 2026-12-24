namespace Orak.Web.Cms.Help;

/// <param name="Text">A resource key in braces, such as <c>{Cms.Form.Save}</c>, stands for the words on the button.</param>
/// <param name="Image">The name of a picture of the panel, or null.</param>
/// <param name="WithoutFabric">Said instead in a shop that sells no fabric; null where the text fits every shop.</param>
public sealed record HelpStep(string Text, string? Image, string? WithoutFabric = null);
