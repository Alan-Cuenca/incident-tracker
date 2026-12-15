using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface IAdjuntoRepository
{
    /// <summary>The attachments of a ticket, oldest first, without their bytes.</summary>
    Task<IEnumerable<AdjuntoTicket>> GetByTicketAsync(int ticketId);
    /// <summary>One attachment with its bytes (for the download), or null.</summary>
    Task<AdjuntoTicket?> GetByIdAsync(int id);
    Task<int> ContarPorTicketAsync(int ticketId);
    Task<AdjuntoTicket> CreateAsync(AdjuntoTicket adjunto);
    Task DeleteAsync(int id);
}
