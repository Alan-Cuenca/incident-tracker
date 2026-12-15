using FISEI.GestionIncidentesHCI.Application.DTOs;
using FISEI.GestionIncidentesHCI.Domain.Enums;

namespace FISEI.GestionIncidentesHCI.Application.Interfaces;

public interface ITicketService
{
    Task<TicketDto?> GetByIdAsync(int id);
    Task<IEnumerable<TicketDto>> GetAllAsync();
    Task<IEnumerable<TicketDto>> GetByUsuarioAsync(int usuarioId);
    Task<IEnumerable<TicketDto>> GetAsignadosAsync(int usuarioId);
    Task<IEnumerable<TicketDto>> GetSinAsignarAsync();
    Task<TicketDto> CreateAsync(CreateTicketDto createTicketDto, int usuarioCreadorId);
    Task<TicketDto> AsignarAsync(int ticketId, int usuarioAsignadoId, int usuarioAsignadorId);
    Task<TicketDto> AsignarAutomaticoAsync(int ticketId);
    Task<TicketDto> EscalarAsync(int ticketId, int usuarioId, string motivo);
    Task<TicketDto> ResolverAsync(int ticketId, string solucion, int usuarioId);
    Task<TicketDto> CerrarAsync(int ticketId, int usuarioId);
    Task<TicketDto> CambiarEstadoAsync(int ticketId, EstadoTicket nuevoEstado, int usuarioId);
    Task<IEnumerable<TicketDto>> DetectarRecurrentesAsync();
    Task ProcesarTicketsVencidosAsync();
}