using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

public interface IComentarioService
{
    Task<IEnumerable<ComentarioDto>> ListarAsync(int ticketId, bool incluirInternos);
    Task<ComentarioDto> AgregarAsync(int ticketId, int usuarioId, string texto, bool esInterno);
}
