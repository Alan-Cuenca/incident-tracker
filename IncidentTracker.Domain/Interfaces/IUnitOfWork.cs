namespace IncidentTracker.Domain.Interfaces;

/// <summary>
/// Makes everything a service operation saves commit or fail together, and holds back side effects
/// (notifications) until the data is really stored.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Runs <paramref name="operation"/> in a transaction; an exception rolls everything back.
    /// A call made while another is running joins it, so operations can call each other.
    /// Actions queued with <see cref="AfterCommitAsync"/> run once the outermost call has committed.
    /// </summary>
    Task<T> ExecuteAsync<T>(Func<Task<T>> operation);

    Task ExecuteAsync(Func<Task> operation);

    /// <summary>Queues <paramref name="action"/> for after the commit; outside a transaction it runs immediately.</summary>
    Task AfterCommitAsync(Func<Task> action);
}
