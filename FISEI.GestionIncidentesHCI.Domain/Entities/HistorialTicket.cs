namespace FISEI.GestionIncidentesHCI.Domain.Entities;

public class HistorialTicket
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public TipoAccionTicket Accion { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }
    public DateTime FechaAccion { get; set; } = DateTime.UtcNow;
}