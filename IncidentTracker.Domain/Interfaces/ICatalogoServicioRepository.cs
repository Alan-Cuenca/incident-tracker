using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface ICatalogoServicioRepository
{
    Task<CatalogoServicio?> GetByIdAsync(int id);
    Task<IEnumerable<CatalogoServicio>> GetAllAsync();
    Task<IEnumerable<CatalogoServicio>> GetByAreaAsync(string area);
    Task<IEnumerable<CatalogoServicio>> GetActivosAsync();
    Task<CatalogoServicio> CreateAsync(CatalogoServicio catalogo);
    Task<CatalogoServicio> UpdateAsync(CatalogoServicio catalogo);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
}