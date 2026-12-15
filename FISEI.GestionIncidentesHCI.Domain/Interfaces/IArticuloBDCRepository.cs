using FISEI.GestionIncidentesHCI.Domain.Entities;

namespace FISEI.GestionIncidentesHCI.Domain.Interfaces;

public interface IArticuloBDCRepository
{
    Task<ArticuloBDC?> GetByIdAsync(int id);
    Task<IEnumerable<ArticuloBDC>> GetAllAsync();
    Task<IEnumerable<ArticuloBDC>> GetPublicosAsync();
    Task<IEnumerable<ArticuloBDC>> BuscarAsync(string termino);
    Task<IEnumerable<ArticuloBDC>> GetByCategoriaAsync(string categoria);
    Task<IEnumerable<ArticuloBDC>> GetMasUsadosAsync(int cantidad = 10);
    Task<ArticuloBDC> CreateAsync(ArticuloBDC articulo);
    Task<ArticuloBDC> UpdateAsync(ArticuloBDC articulo);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task IncrementarContadorUsoAsync(int id);
}