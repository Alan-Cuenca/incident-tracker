using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Domain.Interfaces;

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
    /// <summary>Open tickets past their resolution deadline that have not been handled yet (SlaVencidoNotificado is false).</summary>
    Task<IEnumerable<Ticket>> GetVencidosSLAAsync();
    /// <summary>Open tickets nobody has answered whose first-response deadline passed and was not notified yet.</summary>
    Task<IEnumerable<Ticket>> GetRespuestaVencidaAsync();
    /// <summary>Tickets opened in [desde, hasta) with service and people loaded, for the reports.</summary>
    Task<IEnumerable<Ticket>> GetCreadosEntreAsync(DateTime desde, DateTime hasta);
    Task<IEnumerable<Ticket>> GetRecurrentesAsync();
    Task<Ticket> CreateAsync(Ticket ticket);
    Task<Ticket> UpdateAsync(Ticket ticket);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task<IEnumerable<Ticket>> GetProblemasRelacionadosAsync(string hashProblema);
}