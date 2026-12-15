namespace IncidentTracker.Domain.Entities;

public class HistorialTicket
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    /// <summary>The user who performed the action; null when the system did (auto-assignment, SLA escalation).</summary>
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public TipoAccionTicket Accion { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }
    public DateTime FechaAccion { get; set; } = DateTime.UtcNow;
}