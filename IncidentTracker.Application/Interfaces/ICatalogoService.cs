using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.Interfaces;

public interface ICatalogoService
{
    /// <summary>Active services a ticket can be opened against, with their SLA.</summary>
    Task<IEnumerable<CatalogoServicioDto>> GetActivosAsync();

    /// <summary>
    /// The deadlines a ticket of this service and priority gets: those of the active SLA of the priority,
    /// or the service's own SLA when the priority has none (the same rule <c>TicketService.CreateAsync</c> applies).
    /// Null when the service does not exist.
    /// </summary>
    Task<PlazoSlaDto?> GetPlazoAsync(int catalogoId, PrioridadTicket prioridad);
}
