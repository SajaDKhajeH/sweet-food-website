namespace Orak.Web.Cms;

/// <summary>
/// Marks an endpoint that stays reachable while the user still has a temporary password
/// (<see cref="PasswordChangeGate"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class AllowBeforePasswordChangeAttribute : Attribute;
