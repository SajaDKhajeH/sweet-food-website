namespace Orak.SharedKernel.Entities;

/// <summary>Base type of all entities: a UUIDv7 key generated in code plus audit fields.</summary>
public abstract class Entity : IAuditable
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }
}
