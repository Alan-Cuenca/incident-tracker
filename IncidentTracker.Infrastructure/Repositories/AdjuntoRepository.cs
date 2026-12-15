using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class AdjuntoRepository(ApplicationDbContext db) : IAdjuntoRepository
{
    public async Task<IEnumerable<AdjuntoTicket>> GetByTicketAsync(int ticketId) =>
        // The bytes stay in the database: a list only needs the metadata.
        await db.AdjuntosTicket
            .Where(a => a.TicketId == ticketId)
            .OrderBy(a => a.Fecha).ThenBy(a => a.Id)
            .Select(a => new AdjuntoTicket
            {
                Id = a.Id,
                TicketId = a.TicketId,
                SubidoPorId = a.SubidoPorId,
                SubidoPor = new Usuario { Nombres = a.SubidoPor.Nombres, Apellidos = a.SubidoPor.Apellidos },
                NombreArchivo = a.NombreArchivo,
                TipoContenido = a.TipoContenido,
                Tamano = a.Tamano,
                Fecha = a.Fecha
            })
            .AsNoTracking()
            .ToListAsync();

    public Task<AdjuntoTicket?> GetByIdAsync(int id) =>
        db.AdjuntosTicket.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);

    public Task<int> ContarPorTicketAsync(int ticketId) => db.AdjuntosTicket.CountAsync(a => a.TicketId == ticketId);

    public async Task<AdjuntoTicket> CreateAsync(AdjuntoTicket adjunto)
    {
        db.AdjuntosTicket.Add(adjunto);
        await db.SaveChangesAsync();
        return adjunto;
    }

    public Task DeleteAsync(int id) => db.AdjuntosTicket.Where(a => a.Id == id).ExecuteDeleteAsync();
}
