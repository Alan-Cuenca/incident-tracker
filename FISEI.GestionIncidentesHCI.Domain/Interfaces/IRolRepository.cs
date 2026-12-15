using FISEI.GestionIncidentesHCI.Domain.Entities;
using FISEI.GestionIncidentesHCI.Domain.Enums;

namespace FISEI.GestionIncidentesHCI.Domain.Interfaces;

public interface IRolRepository
{
    Task<Rol?> GetByIdAsync(int id);
    Task<IEnumerable<Rol>> GetAllAsync();
    Task<IEnumerable<Rol>> GetByTipoAsync(TipoRol tipo);
    Task<IEnumerable<Rol>> GetByNivelSoporteAsync(NivelSoporte nivel);
    Task<Rol> CreateAsync(Rol rol);
    Task<Rol> UpdateAsync(Rol rol);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
}