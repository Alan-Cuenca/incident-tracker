using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

/// <summary>Files attached to tickets. Who may see or change them follows the ticket's own permissions.</summary>
public interface IAdjuntoService
{
    /// <summary>The attachments of a ticket the user can see; empty for one they cannot.</summary>
    Task<IEnumerable<AdjuntoDto>> ListarAsync(UsuarioDto actor, int ticketId);
    /// <summary>Stores the file (size, type and count limits apply). Reads at most the allowed size from the stream.</summary>
    Task<AdjuntoDto> SubirAsync(UsuarioDto actor, int ticketId, string nombreArchivo, Stream contenido);
    /// <summary>Null when the attachment does not exist, is not part of that ticket, or the user cannot see the ticket.</summary>
    Task<AdjuntoArchivoDto?> DescargarAsync(UsuarioDto actor, int ticketId, int adjuntoId);
    /// <summary>The uploader or a supervisor removes it, while the ticket is not closed or cancelled.</summary>
    Task EliminarAsync(UsuarioDto actor, int ticketId, int adjuntoId);
}
