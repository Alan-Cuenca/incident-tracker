using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class NotificacionRepository(ApplicationDbContext db) : INotificacionRepository
{
    public async Task<Notificacion> CreateAsync(Notificacion notificacion)
    {
        db.Notificaciones.Add(notificacion);
        await db.SaveChangesAsync();
        return notificacion;
    }

    public async Task<IEnumerable<Notificacion>> GetByUsuarioAsync(int usuarioId, bool soloNoLeidas = false, int maximo = 50)
    {
        var query = db.Notificaciones.Where(n => n.UsuarioId == usuarioId);
        if (soloNoLeidas)
            query = query.Where(n => !n.Leida);

        return await query
            .OrderByDescending(n => n.FechaCreacion).ThenByDescending(n => n.Id)
            .Take(maximo)
            .AsNoTracking().ToListAsync();
    }

    public Task<int> ContarNoLeidasAsync(int usuarioId) =>
        db.Notificaciones.CountAsync(n => n.UsuarioId == usuarioId && !n.Leida);

    public Task MarcarLeidaAsync(int notificacionId, int usuarioId) => db.Notificaciones
        .Where(n => n.Id == notificacionId && n.UsuarioId == usuarioId)
        .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true));

    public Task MarcarTodasLeidasAsync(int usuarioId) => db.Notificaciones
        .Where(n => n.UsuarioId == usuarioId && !n.Leida)
        .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true));
}
