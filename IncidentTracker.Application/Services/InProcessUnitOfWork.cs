using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

/// <summary>
/// A unit of work without a database transaction: it only keeps the "after commit" ordering
/// (side effects run once the outermost operation has finished). For unit tests and in-memory use;
/// the web app uses the EF Core one, which also wraps the operation in a transaction.
/// </summary>
public class InProcessUnitOfWork : IUnitOfWork
{
    private readonly List<Func<Task>> _afterCommit = new();
    private int _depth;

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        if (_depth > 0)
            return await operation();

        _depth = 1;
        T result;
        try
        {
            result = await operation();
        }
        catch
        {
            _afterCommit.Clear();
            throw;
        }
        finally
        {
            _depth = 0;
        }

        await RunAfterCommitAsync();
        return result;
    }

    public async Task ExecuteAsync(Func<Task> operation) =>
        await ExecuteAsync<object?>(async () => { await operation(); return null; });

    public Task AfterCommitAsync(Func<Task> action)
    {
        if (_depth == 0)
            return action();

        _afterCommit.Add(action);
        return Task.CompletedTask;
    }

    private async Task RunAfterCommitAsync()
    {
        var pending = _afterCommit.ToList();
        _afterCommit.Clear();
        foreach (var action in pending)
            await action();
    }
}
