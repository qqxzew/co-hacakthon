namespace Hacek.Api.Infrastructure.Admin;

/// <summary>Raised after an admin write (create, update, approve) so content caches can reload.
/// The default registration (<see cref="ContentChangedBroadcaster"/>) forwards to every registered
/// <see cref="IContentChangeObserver"/> (the RAG indexer, the content catalog cache, …).</summary>
public interface IContentChanged
{
    void Notify();
}

/// <summary>Something that reacts to admin content changes. Register as many as needed
/// (<c>services.AddSingleton&lt;IContentChangeObserver, X&gt;()</c>). Must return quickly: it runs inline
/// after the admin write, so heavy work belongs on a background signal.</summary>
public interface IContentChangeObserver
{
    void OnContentChanged();
}

/// <summary>Fans <see cref="IContentChanged.Notify"/> out to all observers; one failing observer never
/// fails the admin write or blocks the others.</summary>
internal sealed class ContentChangedBroadcaster(IEnumerable<IContentChangeObserver> observers, ILogger<ContentChangedBroadcaster> logger)
    : IContentChanged
{
    public void Notify()
    {
        foreach (var observer in observers)
        {
            try
            {
                observer.OnContentChanged();
            }
            catch (Exception ex)
            {
                logger.LogWarning("Content change observer {Observer} failed ({ErrorType})", observer.GetType().Name, ex.GetType().Name);
            }
        }
    }
}
