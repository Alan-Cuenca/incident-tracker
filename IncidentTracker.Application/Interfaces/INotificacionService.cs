using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

/// <summary>Reading side of the in-app notifications (the sending side is <see cref="INotificationService"/>).</summary>
public interface INotificacionService
{
    Task<IEnumerable<NotificacionDto>> GetDeUsuarioAsync(int usuarioId, bool soloNoLeidas = false);
    Task<int> ContarNoLeidasAsync(int usuarioId);
    /// <summary>Only marks the notification if it belongs to the user.</summary>
    Task MarcarLeidaAsync(int notificacionId, int usuarioId);
    Task MarcarTodasLeidasAsync(int usuarioId);
}
