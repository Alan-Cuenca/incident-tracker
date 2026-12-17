using IncidentTracker.Application.Interfaces;

namespace IncidentTracker.Web.Services;

/// <summary>
/// Background job that applies the time-based rules nothing else triggers: escalating critical tickets
/// whose SLA expired, and flagging recurring problems. Runs every <c>Monitoring:IntervalMinutes</c> (default 5).
/// </summary>
public sealed class SlaMonitorService(
    IServiceScopeFactory scopeFactory,
    IBloqueoDistribuido bloqueos,
    IConfiguration configuration,
    ILogger<SlaMonitorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = Math.Max(1, configuration.GetValue("Monitoring:IntervalMinutes", 5));
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            // With several instances only one runs the checks at a time; the others skip this round.
            await using var candado = await bloqueos.AdquirirAsync("sla-monitor", TimeSpan.Zero, ct);
            if (candado is null)
            {
                logger.LogDebug("Another instance is running the SLA monitor");
                return;
            }

            // Fresh scope (own DbContext) per run; a failure is logged and the next run tries again.
            await using var scope = scopeFactory.CreateAsyncScope();
            var tickets = scope.ServiceProvider.GetRequiredService<ITicketService>();
            await tickets.ProcesarTicketsVencidosAsync();
            await tickets.DetectarRecurrentesAsync();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SLA monitor run failed");
        }
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            return await timer.WaitForNextTickAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
