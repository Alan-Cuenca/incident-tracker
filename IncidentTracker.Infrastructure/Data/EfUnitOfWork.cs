using IncidentTracker.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Data;

/// <summary>
/// One database transaction around a service operation. Repositories keep calling SaveChanges as before;
/// inside <see cref="ExecuteAsync{T}"/> those saves (and the atomic workload updates) belong to the transaction.
/// </summary>
public sealed class EfUnitOfWork(ApplicationDbContext db) : IUnitOfWork
{
    private readonly List<Func<Task>> _afterCommit = new();
    private int _depth;

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        if (_depth > 0)
            return await operation(); // joins the running transaction

        T result = default!;

        // The execution strategy lets the whole block be retried as a unit if a retrying strategy is configured.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _afterCommit.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            _depth = 1;
            try
            {
                result = await operation();
                await transaction.CommitAsync();
            }
            catch
            {
                _afterCommit.Clear();
                await transaction.RollbackAsync();
                // Whatever the failed operation changed in memory must not be saved by a later SaveChanges.
                db.ChangeTracker.Clear();
                throw;
            }
            finally
            {
                _depth = 0;
            }
        });

        var pending = _afterCommit.ToList();
        _afterCommit.Clear();
        foreach (var action in pending)
            await action();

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
}
