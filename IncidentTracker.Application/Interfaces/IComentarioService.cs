using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

public interface IComentarioService
{
    Task<IEnumerable<ComentarioDto>> ListarAsync(int ticketId, bool incluirInternos);
    /// <summary>
    /// Adds a comment, with files if given. All or nothing: if one file is refused (type, size, content, virus, too many)
    /// the comment is not added either.
    /// </summary>
    Task<ComentarioDto> AgregarAsync(int ticketId, int usuarioId, string texto, bool esInterno, IReadOnlyList<ArchivoNuevoDto>? archivos = null);
}
