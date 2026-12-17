using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Web.Services;

/// <summary>
/// Every few seconds, looks in the database for notifications created by other instances and tells the sessions of this
/// one (<c>Realtime:PollSeconds</c>, default 3; 0 turns it off, which is fine with a single instance).
/// </summary>
public sealed class SondeoDeAvisosService(
    IServiceScopeFactory scopeFactory,
    IRealtimeNotifier notificador,
    IConfiguration configuration,
    ILogger<SondeoDeAvisosService> logger) : BackgroundService
{
    private readonly SincronizadorDeAvisos _sincronizador = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var segundos = configuration.GetValue("Realtime:PollSeconds", 3);
        if (segundos <= 0)
            return;

        using var temporizador = new PeriodicTimer(TimeSpan.FromSeconds(segundos));
        try
        {
            do
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await _sincronizador.SincronizarAsync(scope.ServiceProvider.GetRequiredService<INotificacionRepository>(), notificador);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The database may be restarting: the next look tries again.
                    logger.LogWarning(ex, "Could not look for notifications from other instances");
                }
            }
            while (await temporizador.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
