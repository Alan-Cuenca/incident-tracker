namespace IncidentTracker.Domain.Entities;

/// <summary>A file attached to a ticket. The bytes live in the database, next to the ticket they belong to.</summary>
public class AdjuntoTicket
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int SubidoPorId { get; set; }
    public Usuario SubidoPor { get; set; } = null!;
    public string NombreArchivo { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public long Tamano { get; set; }
    public byte[] Contenido { get; set; } = [];
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
