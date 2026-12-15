using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface IComentarioRepository
{
    Task<ComentarioTicket> CreateAsync(ComentarioTicket comentario);
    /// <summary>Oldest first, with the author loaded. Internal notes only when <paramref name="incluirInternos"/>.</summary>
    Task<IEnumerable<ComentarioTicket>> GetByTicketAsync(int ticketId, bool incluirInternos);
}
