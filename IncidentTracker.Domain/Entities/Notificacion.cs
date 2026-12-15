namespace IncidentTracker.Domain.Entities;

/// <summary>An in-app notification addressed to one user, optionally about a ticket.</summary>
public class Notificacion
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public int? TicketId { get; set; }
    public Ticket? Ticket { get; set; }
    public string Mensaje { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public bool Leida { get; set; }
}
