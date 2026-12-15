using System.Collections.Concurrent;
using IncidentTracker.Application.Interfaces;

namespace IncidentTracker.Web.Services;

/// <summary>
/// In-memory fan-out of "you have a new notification" to the Blazor circuits of that user.
/// Singleton, so it only reaches sessions on this server instance; running several instances would need a
/// shared backplane (Redis, SignalR scale-out) behind the same <see cref="IRealtimeNotifier"/>.
/// </summary>
public sealed class UserNotificationHub(ILogger<UserNotificationHub> logger) : IRealtimeNotifier
{
    private readonly ConcurrentDictionary<int, ConcurrentDictionary<Guid, Func<Task>>> _suscriptores = new();

    /// <summary>Calls <paramref name="alNotificar"/> on every new notification of the user, until disposed.</summary>
    public IDisposable Suscribir(int usuarioId, Func<Task> alNotificar)
    {
        var id = Guid.NewGuid();
        var delUsuario = _suscriptores.GetOrAdd(usuarioId, _ => new());
        delUsuario[id] = alNotificar;
        return new Suscripcion(() => delUsuario.TryRemove(id, out _));
    }

    public async Task NuevaNotificacionAsync(int usuarioId)
    {
        if (!_suscriptores.TryGetValue(usuarioId, out var delUsuario))
            return;

        foreach (var handler in delUsuario.Values)
        {
            try
            {
                await handler();
            }
            catch (Exception ex)
            {
                // One closed or broken circuit must not stop the others from being told.
                logger.LogDebug(ex, "A notification subscriber failed");
            }
        }
    }

    private sealed class Suscripcion(Action alCancelar) : IDisposable
    {
        public void Dispose() => alCancelar();
    }
}
