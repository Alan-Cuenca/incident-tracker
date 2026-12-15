using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class TicketRepository(ApplicationDbContext db) : ITicketRepository
{
    // Tickets that no longer count as work in progress.
    private static readonly EstadoTicket[] EstadosFinales =
        [EstadoTicket.Resuelto, EstadoTicket.Cerrado, EstadoTicket.Cancelado];

    /// <summary>Tickets with the references the DTO mapping needs (no history).</summary>
    private IQueryable<Ticket> ConReferencias() => db.Tickets
        .Include(t => t.UsuarioCreador)
        .Include(t => t.UsuarioAsignado)
        .Include(t => t.CatalogoServicio);

    private IQueryable<Ticket> Listado(IQueryable<Ticket> query) =>
        query.OrderByDescending(t => t.FechaCreacion).ThenByDescending(t => t.Id);

    public Task<Ticket?> GetByIdAsync(int id) => ConReferencias()
        .Include(t => t.Historial.OrderBy(h => h.FechaAccion).ThenBy(h => h.Id)).ThenInclude(h => h.Usuario)
        .AsSplitQuery()
        .FirstOrDefaultAsync(t => t.Id == id);

    // Read-only listings are not tracked, so they never return stale copies of tickets
    // another request has already changed.
    public async Task<IEnumerable<Ticket>> GetAllAsync() =>
        await Listado(ConReferencias()).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetByUsuarioCreadorAsync(int usuarioId) =>
        await Listado(ConReferencias().Where(t => t.UsuarioCreadorId == usuarioId)).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetByUsuarioAsignadoAsync(int usuarioId) =>
        await Listado(ConReferencias().Where(t => t.UsuarioAsignadoId == usuarioId)).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetByEstadoAsync(EstadoTicket estado) =>
        await Listado(ConReferencias().Where(t => t.Estado == estado)).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetByPrioridadAsync(PrioridadTicket prioridad) =>
        await Listado(ConReferencias().Where(t => t.Prioridad == prioridad)).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetByNivelSoporteAsync(NivelSoporte nivel) =>
        await Listado(ConReferencias().Where(t => t.NivelActual == nivel)).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetSinAsignarAsync() =>
        await Listado(ConReferencias().Where(t => t.UsuarioAsignadoId == null && !EstadosFinales.Contains(t.Estado)))
            .AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetVencidosSLAAsync()
    {
        var ahora = DateTime.UtcNow;
        // Tracked on purpose: the service may escalate these tickets straight away.
        return await ConReferencias()
            .Where(t => t.FechaVencimientoSLA != null && t.FechaVencimientoSLA < ahora
                        && !t.SlaVencidoNotificado && t.FechaInicioPausaSla == null && !EstadosFinales.Contains(t.Estado))
            .OrderBy(t => t.FechaVencimientoSLA)
            .ToListAsync();
    }

    public async Task<IEnumerable<Ticket>> GetRespuestaVencidaAsync()
    {
        var ahora = DateTime.UtcNow;
        return await ConReferencias()
            .Where(t => t.FechaVencimientoRespuesta != null && t.FechaVencimientoRespuesta < ahora
                        && t.FechaPrimeraRespuesta == null && !t.RespuestaVencidaNotificada
                        && t.FechaInicioPausaSla == null && !EstadosFinales.Contains(t.Estado))
            .OrderBy(t => t.FechaVencimientoRespuesta)
            .ToListAsync();
    }

    public async Task<IEnumerable<Ticket>> GetCreadosEntreAsync(DateTime desde, DateTime hasta) =>
        await ConReferencias()
            .Where(t => t.FechaCreacion >= desde && t.FechaCreacion < hasta)
            .OrderBy(t => t.FechaCreacion)
            .AsNoTracking()
            .ToListAsync();

    public async Task<IEnumerable<Ticket>> GetRecurrentesAsync() =>
        await Listado(ConReferencias().Where(t => t.EsRecurrente)).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Ticket>> GetProblemasRelacionadosAsync(string hashProblema) =>
        await Listado(ConReferencias().Where(t => t.HashProblema == hashProblema)).AsNoTracking().ToListAsync();

    public async Task<Ticket> CreateAsync(Ticket ticket)
    {
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        await CargarReferenciasAsync(ticket);
        return ticket;
    }

    public async Task<Ticket> UpdateAsync(Ticket ticket)
    {
        // Entities from GetByIdAsync are tracked, so this is normally just SaveChanges;
        // Update() covers a ticket that was loaded elsewhere.
        if (db.Entry(ticket).State == EntityState.Detached)
            db.Reanexar(ticket);

        await db.SaveChangesAsync();
        await CargarReferenciasAsync(ticket);
        return ticket;
    }

    public async Task DeleteAsync(int id)
    {
        var ticket = await db.Tickets.FindAsync(id);
        if (ticket is null) return;
        db.Tickets.Remove(ticket);
        await db.SaveChangesAsync();
    }

    public Task<bool> ExistsAsync(int id) => db.Tickets.AnyAsync(t => t.Id == id);

    /// <summary>
    /// Changing a foreign key does not refresh the navigation property, so reload the references
    /// whose key no longer matches (the DTO shows creator, assignee and catalog names).
    /// </summary>
    private async Task CargarReferenciasAsync(Ticket ticket)
    {
        var entry = db.Entry(ticket);

        if (ticket.UsuarioCreador?.Id != ticket.UsuarioCreadorId)
            await entry.Reference(t => t.UsuarioCreador).LoadAsync();

        if (ticket.UsuarioAsignadoId is null)
            ticket.UsuarioAsignado = null;
        else if (ticket.UsuarioAsignado?.Id != ticket.UsuarioAsignadoId)
            await entry.Reference(t => t.UsuarioAsignado).LoadAsync();

        if (ticket.CatalogoServicio?.Id != ticket.CatalogoServicioId)
            await entry.Reference(t => t.CatalogoServicio).LoadAsync();
    }
}
