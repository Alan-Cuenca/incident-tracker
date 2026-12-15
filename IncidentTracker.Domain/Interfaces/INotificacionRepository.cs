using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface INotificacionRepository
{
    Task<Notificacion> CreateAsync(Notificacion notificacion);
    Task<IEnumerable<Notificacion>> GetByUsuarioAsync(int usuarioId, bool soloNoLeidas = false, int maximo = 50);
    Task<int> ContarNoLeidasAsync(int usuarioId);
    Task MarcarLeidaAsync(int notificacionId, int usuarioId);
    Task MarcarTodasLeidasAsync(int usuarioId);
}
