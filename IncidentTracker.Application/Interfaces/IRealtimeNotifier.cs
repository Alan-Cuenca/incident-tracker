namespace IncidentTracker.Application.Interfaces;

/// <summary>
/// Tells a user's open sessions that a new notification was stored, so the screen can refresh without a reload.
/// The notification itself is already persisted; this is only the "go look" signal.
/// </summary>
public interface IRealtimeNotifier
{
    Task NuevaNotificacionAsync(int usuarioId);
}
