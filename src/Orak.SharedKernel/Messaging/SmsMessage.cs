namespace Orak.SharedKernel.Messaging;

/// <param name="To">Canonical mobile number <c>09xxxxxxxxx</c>.</param>
/// <param name="Text">Unicode text; Persian is the normal case.</param>
public sealed record SmsMessage(string To, string Text);
