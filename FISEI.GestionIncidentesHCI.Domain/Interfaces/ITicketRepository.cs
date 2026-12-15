using FISEI.GestionIncidentesHCI.Domain.Entities;
using FISEI.GestionIncidentesHCI.Domain.Enums;

namespace FISEI.GestionIncidentesHCI.Domain.Interfaces;

public interface ITicketRepository
{
    Task<Ticket?> GetByIdAsync(int id);
    Task<IEnumerable<Ticket>> GetAllAsync();
    Task<IEnumerable<Ticket>> GetByUsuarioCreadorAsync(int usuarioId);
    Task<IEnumerable<Ticket>> GetByUsuarioAsignadoAsync(int usuarioId);
    Task<IEnumerable<Ticket>> GetByEstadoAsync(EstadoTicket estado);
    Task<IEnumerable<Ticket>> GetByPrioridadAsync(PrioridadTicket prioridad);
    Task<IEnumerable<Ticket>> GetByNivelSoporteAsync(NivelSoporte nivel);
    Task<IEnumerable<Ticket>> GetSinAsignarAsync();
    Task<IEnumerable<Ticket>> GetVencidosSLAAsync();
    Task<IEnumerable<Ticket>> GetRecurrentesAsync();
    Task<Ticket> CreateAsync(Ticket ticket);
    Task<Ticket> UpdateAsync(Ticket ticket);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task<IEnumerable<Ticket>> GetProblemasRelatcionadosAsync(string hashProblema);
}