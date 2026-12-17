using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface INotificacionRepository
{
    Task<Notificacion> CreateAsync(Notificacion notificacion);
    Task<IEnumerable<Notificacion>> GetByUsuarioAsync(int usuarioId, bool soloNoLeidas = false, int maximo = 50);
    Task<int> ContarNoLeidasAsync(int usuarioId);
    Task MarcarLeidaAsync(int notificacionId, int usuarioId);
    Task MarcarTodasLeidasAsync(int usuarioId);
    /// <summary>The highest notification id, or 0 if there are none.</summary>
    Task<int> UltimoIdAsync();
    /// <summary>The id and addressee of every notification with an id above <paramref name="desdeId"/> (no messages).</summary>
    Task<IReadOnlyList<(int Id, int UsuarioId)>> GetRecientesAsync(int desdeId);
}
