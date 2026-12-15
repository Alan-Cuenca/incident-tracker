namespace IncidentTracker.Web.Services;

/// <summary>
/// Runs one operation in its own DI scope, and therefore with its own <c>DbContext</c>.
/// A Blazor Server circuit lives as long as the browser tab, so a circuit-wide context would keep
/// stale entities and fail when two components query at once; one scope per operation avoids both.
/// </summary>
public sealed class ScopedServiceRunner(IServiceScopeFactory scopeFactory)
{
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task RunAsync<TService>(Func<TService, Task> action) where TService : notnull
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
