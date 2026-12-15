using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class ComentarioRepository(ApplicationDbContext db) : IComentarioRepository
{
    public async Task<ComentarioTicket> CreateAsync(ComentarioTicket comentario)
    {
        db.ComentariosTicket.Add(comentario);
        await db.SaveChangesAsync();
        // Load the author so the caller can show the name.
        await db.Entry(comentario).Reference(c => c.Usuario).LoadAsync();
        return comentario;
    }

    public async Task<IEnumerable<ComentarioTicket>> GetByTicketAsync(int ticketId, bool incluirInternos)
    {
        var query = db.ComentariosTicket.Include(c => c.Usuario).Where(c => c.TicketId == ticketId);
        if (!incluirInternos)
            query = query.Where(c => !c.EsInterno);

        return await query.OrderBy(c => c.FechaCreacion).ThenBy(c => c.Id).AsNoTracking().ToListAsync();
    }
}
