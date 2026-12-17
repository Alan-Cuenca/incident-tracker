namespace IncidentTracker.Application.Interfaces;

/// <summary>
/// A lock shared by every instance of the app that uses the same database, for what must happen in one place at a time
/// (the SLA checks, the migrations on startup).
/// </summary>
public interface IBloqueoDistribuido
{
    /// <summary>
    /// Takes the lock called <paramref name="nombre"/>, waiting up to <paramref name="espera"/> (zero: do not wait).
    /// Returns null if somebody else holds it; disposing the result releases it. The lock is also released if this
    /// instance dies, since it lives as long as its database connection.
    /// </summary>
    Task<IAsyncDisposable?> AdquirirAsync(string nombre, TimeSpan espera, CancellationToken cancellationToken = default);
}
