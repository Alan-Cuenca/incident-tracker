using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

public interface ICatalogoService
{
    /// <summary>Active services a ticket can be opened against, with their SLA.</summary>
    Task<IEnumerable<CatalogoServicioDto>> GetActivosAsync();
}
