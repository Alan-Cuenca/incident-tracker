using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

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
    Task<IEnumerable<string>> GetCategoriasAsync();
    /// <summary>Articles linked to a ticket, oldest link first.</summary>
    Task<IEnumerable<ArticuloBDC>> GetByTicketAsync(int ticketId);
    /// <summary>Links the article to the ticket and counts one use. Returns false when it was already linked.</summary>
    Task<bool> VincularATicketAsync(int articuloId, int ticketId);
    Task DesvincularDeTicketAsync(int articuloId, int ticketId);
    /// <summary>The rating the user gave the article, or null.</summary>
    Task<int?> GetCalificacionAsync(int articuloId, int usuarioId);
    /// <summary>Saves (or replaces) the user's rating and refreshes the article's average and count.</summary>
    Task CalificarAsync(int articuloId, int usuarioId, int valor);
}