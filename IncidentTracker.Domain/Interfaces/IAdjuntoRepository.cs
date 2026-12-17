using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface IAdjuntoRepository
{
    /// <summary>
    /// The attachments of a ticket, oldest first, without their bytes. The ones sent with an internal note
    /// come only when <paramref name="incluirDeNotasInternas"/> is set.
    /// </summary>
    Task<IEnumerable<AdjuntoTicket>> GetByTicketAsync(int ticketId, bool incluirDeNotasInternas);
    /// <summary>One attachment with its bytes (for the download) and its comment, or null.</summary>
    Task<AdjuntoTicket?> GetByIdAsync(int id);
    Task<int> ContarPorTicketAsync(int ticketId);
    Task<AdjuntoTicket> CreateAsync(AdjuntoTicket adjunto);
    Task DeleteAsync(int id);
}
