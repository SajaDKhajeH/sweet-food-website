namespace Orak.SharedKernel.Caching;

/// <summary>Tells the public app that what it remembers of the current tenant is out of date (ADR-0014).</summary>
public interface ICacheInvalidationPublisher
{
    /// <summary>
    /// Stages a row in the current unit of work, like an audit entry: the caller's next <c>SaveChanges</c> stores it, in
    /// the transaction of the change it is about. Whatever changes something that visitors see has to call this.
    /// </summary>
    /// <param name="tag">One of <see cref="CacheTags"/>.</param>
    void Publish(string tag);
}
