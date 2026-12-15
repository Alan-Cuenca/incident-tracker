namespace IncidentTracker.Domain.Entities;

/// <summary>A message on a ticket's thread. Internal ones are visible to support staff only.</summary>
public class ComentarioTicket
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public string Texto { get; set; } = string.Empty;
    /// <summary>Internal note: hidden from the requester.</summary>
    public bool EsInterno { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
