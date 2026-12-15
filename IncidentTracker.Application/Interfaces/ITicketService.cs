using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.Interfaces;

public interface ITicketService
{
    Task<TicketDto?> GetByIdAsync(int id);
    Task<IEnumerable<TicketDto>> GetAllAsync();
    Task<IEnumerable<TicketDto>> GetByUsuarioAsync(int usuarioId);
    Task<IEnumerable<TicketDto>> GetAsignadosAsync(int usuarioId);
    Task<IEnumerable<TicketDto>> GetSinAsignarAsync();
    Task<TicketDto> CreateAsync(CreateTicketDto createTicketDto, int usuarioCreadorId);
    /// <param name="usuarioAsignadorId">Who assigns the ticket; null when the system does it.</param>
    Task<TicketDto> AsignarAsync(int ticketId, int usuarioAsignadoId, int? usuarioAsignadorId);
    Task<TicketDto> AsignarAutomaticoAsync(int ticketId);
    /// <param name="usuarioId">Who escalates the ticket; null when the system does it (SLA expiry).</param>
    Task<TicketDto> EscalarAsync(int ticketId, int? usuarioId, string motivo);
    Task<TicketDto> ResolverAsync(int ticketId, string solucion, int usuarioId);
    Task<TicketDto> CerrarAsync(int ticketId, int usuarioId);
    Task<TicketDto> CambiarEstadoAsync(int ticketId, EstadoTicket nuevoEstado, int usuarioId);
    Task<IEnumerable<TicketDto>> DetectarRecurrentesAsync();
    Task ProcesarTicketsVencidosAsync();
}