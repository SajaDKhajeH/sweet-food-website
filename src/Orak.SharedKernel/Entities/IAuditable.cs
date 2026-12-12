namespace Orak.SharedKernel.Entities;

/// <summary>Common audit fields; values are stamped by persistence, never by application code.</summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }

    Guid? CreatedBy { get; }

    DateTimeOffset? UpdatedAt { get; }

    Guid? UpdatedBy { get; }
}
