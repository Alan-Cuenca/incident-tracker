using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.DTOs;

public class HistorialTicketDto
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    /// <summary>Who did it; "Sistema" for automatic actions.</summary>
    public string UsuarioNombre { get; set; } = "Sistema";
    public TipoAccionTicket Accion { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }
    public DateTime FechaAccion { get; set; }
}
