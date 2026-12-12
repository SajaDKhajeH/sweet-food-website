namespace Orak.SharedKernel.Auditing;

public interface IAuditService
{
    /// <summary>
    /// Stages an entry in the current unit of work. It is persisted by the caller's next
    /// <c>SaveChanges</c>, atomically with the change it describes.
    /// </summary>
    void Record(AuditEntry entry);
}
