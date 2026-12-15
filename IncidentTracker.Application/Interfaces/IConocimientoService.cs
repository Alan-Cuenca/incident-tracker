using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

/// <summary>The knowledge base, as seen by a signed-in user (visibility and write rules included).</summary>
public interface IConocimientoService
{
    /// <summary>Visible articles, newest first; with a search text, the best matches first.</summary>
    Task<IEnumerable<ArticuloDto>> ListarAsync(UsuarioDto actor, string? busqueda = null, string? categoria = null);
    Task<IEnumerable<string>> CategoriasAsync(UsuarioDto actor);
    /// <summary>Null when the article does not exist or the user may not read it.</summary>
    Task<ArticuloDto?> GetAsync(UsuarioDto actor, int id);
    Task<ArticuloDto> GuardarAsync(UsuarioDto actor, SaveArticuloDto dto);
    /// <summary>Rates an article from 1 to 5 (a second rating replaces the first). Returns the article with its new average.</summary>
    Task<ArticuloDto> CalificarAsync(UsuarioDto actor, int articuloId, int valor);
    Task EliminarAsync(UsuarioDto actor, int id);

    /// <summary>Articles linked to a ticket the user can see (only the readable ones).</summary>
    Task<IEnumerable<ArticuloDto>> DeTicketAsync(UsuarioDto actor, int ticketId);
    /// <summary>Support only: articles that match the words of the ticket and are not linked to it yet.</summary>
    Task<IEnumerable<ArticuloDto>> SugeridosParaTicketAsync(UsuarioDto actor, int ticketId);
    Task VincularATicketAsync(UsuarioDto actor, int ticketId, int articuloId);
    Task DesvincularDeTicketAsync(UsuarioDto actor, int ticketId, int articuloId);
}
