namespace IncidentTracker.Application.DTOs;

public class AdjuntoDto
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    /// <summary>The comment it was sent with; null for a file attached to the ticket itself.</summary>
    public int? ComentarioId { get; set; }
    public string NombreArchivo { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public long Tamano { get; set; }
    public int SubidoPorId { get; set; }
    public string SubidoPorNombre { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
}

/// <summary>A file ready to be sent to the browser.</summary>
public class AdjuntoArchivoDto
{
    public string NombreArchivo { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public byte[] Contenido { get; set; } = [];
}

/// <summary>A file read from the browser, on its way to be stored with a comment.</summary>
public record ArchivoNuevoDto(string Nombre, byte[] Contenido);
