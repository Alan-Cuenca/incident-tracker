using IncidentTracker.Infrastructure.Email;

namespace IncidentTracker.Web.Services;

/// <summary>
/// Background worker that delivers the queued e-mails one by one. A failed delivery is retried a couple of
/// times with a growing pause and then logged and dropped, so one bad message never blocks the rest.
/// </summary>
public sealed class EmailDispatcherService(
    EmailQueue queue,
    SmtpEmailTransport transport,
    ILogger<EmailDispatcherService> logger) : BackgroundService
{
    private static readonly TimeSpan[] Pausas = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var mensaje in queue.Reader.ReadAllAsync(stoppingToken))
            await EnviarConReintentosAsync(mensaje, stoppingToken);
    }

    private async Task EnviarConReintentosAsync(EmailMessage mensaje, CancellationToken ct)
    {
        for (var intento = 0; ; intento++)
        {
            try
            {
                await transport.SendAsync(mensaje, ct);
                logger.LogInformation("E-mail \"{Subject}\" sent", mensaje.Subject);
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                if (intento >= Pausas.Length)
                {
                    logger.LogError(ex, "E-mail \"{Subject}\" could not be delivered; dropped", mensaje.Subject);
                    return;
                }

                logger.LogWarning(ex, "E-mail delivery failed (attempt {Attempt}); retrying", intento + 1);
                try { await Task.Delay(Pausas[intento], ct); }
                catch (OperationCanceledException) { return; }
            }
        }
    }
}
