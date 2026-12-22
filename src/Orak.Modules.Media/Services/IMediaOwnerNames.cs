namespace Orak.Modules.Media.Services;

/// <summary>
/// Implemented by the modules that report to <see cref="IMediaUsageWriter"/>, so that the library can say what an
/// image is used in by name.
/// </summary>
public interface IMediaOwnerNames
{
    /// <returns>Names by id; nothing for a type of another module or one that has no names.</returns>
    Task<IReadOnlyDictionary<Guid, string>> FindAsync(string ownerType, IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
