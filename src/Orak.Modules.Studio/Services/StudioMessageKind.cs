namespace Orak.Modules.Studio.Services;

/// <summary>What an SMS about a request says.</summary>
public enum StudioMessageKind
{
    /// <summary>To the studio: there is a new one.</summary>
    NewToStaff,

    /// <summary>To the customer: it has arrived.</summary>
    Received,

    /// <summary>To the customer: the address of the films.</summary>
    Link,

    /// <summary>To somebody of the staff: it is yours now.</summary>
    Assigned,
}
