using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class NotificacionService(INotificacionRepository notificaciones) : INotificacionService
{
    public async Task<IEnumerable<NotificacionDto>> GetDeUsuarioAsync(int usuarioId, bool soloNoLeidas = false) =>
        (await notificaciones.GetByUsuarioAsync(usuarioId, soloNoLeidas))
            .Select(n => new NotificacionDto
            {
                Id = n.Id,
                TicketId = n.TicketId,
                Mensaje = n.Mensaje,
                FechaCreacion = n.FechaCreacion,
                Leida = n.Leida
            })
            .ToList();

    public Task<int> ContarNoLeidasAsync(int usuarioId) => notificaciones.ContarNoLeidasAsync(usuarioId);

    public Task MarcarLeidaAsync(int notificacionId, int usuarioId) =>
        notificaciones.MarcarLeidaAsync(notificacionId, usuarioId);

    public Task MarcarTodasLeidasAsync(int usuarioId) => notificaciones.MarcarTodasLeidasAsync(usuarioId);
}
