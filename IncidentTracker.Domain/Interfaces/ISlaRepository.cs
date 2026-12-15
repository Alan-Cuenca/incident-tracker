using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface ISlaRepository
{
    Task<SLA?> GetByIdAsync(int id);
    Task<IEnumerable<SLA>> GetAllAsync();
    /// <summary>The active SLA that applies to tickets of this priority, if one is defined.</summary>
    Task<SLA?> GetActivoPorPrioridadAsync(PrioridadTicket prioridad);
    Task<SLA> CreateAsync(SLA sla);
    Task<SLA> UpdateAsync(SLA sla);
}
