namespace IncidentTracker.Application.DTOs;

public class ComentarioDto
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    /// <summary>Internal note, visible to support staff only.</summary>
    public bool EsInterno { get; set; }
    public DateTime FechaCreacion { get; set; }
}
