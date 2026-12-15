using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.DTOs;

public class TicketDto
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int UsuarioCreadorId { get; set; }
    public string UsuarioCreadorNombre { get; set; } = string.Empty;
    public int? UsuarioAsignadoId { get; set; }
    public string? UsuarioAsignadoNombre { get; set; }
    public int CatalogoServicioId { get; set; }
    public string CatalogoServicioNombre { get; set; } = string.Empty;
    public EstadoTicket Estado { get; set; }
    public PrioridadTicket Prioridad { get; set; }
    public NivelSoporte NivelActual { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaAsignacion { get; set; }
    public DateTime? FechaResolucion { get; set; }
    public DateTime? FechaVencimientoSLA { get; set; }
    /// <summary>When the first answer from support is due.</summary>
    public DateTime? FechaVencimientoRespuesta { get; set; }
    /// <summary>When support first acted on the ticket; null while nobody has.</summary>
    public DateTime? FechaPrimeraRespuesta { get; set; }
    /// <summary>The deadlines count business hours only.</summary>
    public bool UsaHorarioLaboral { get; set; }
    /// <summary>The ticket waits for the requester and its SLA clock is stopped.</summary>
    public bool SlaEnPausa { get; set; }
    public string? NotasInternas { get; set; }
    public string? SolucionAplicada { get; set; }
    public int ContadorEscalamiento { get; set; }
    public bool EsRecurrente { get; set; }
    /// <summary>Still being worked on (not resolved, closed or cancelled).</summary>
    public bool EstaAbierto => Estado is not (EstadoTicket.Resuelto or EstadoTicket.Cerrado or EstadoTicket.Cancelado);
    /// <summary>Only filled when a single ticket is loaded (detail view), oldest entry first.</summary>
    public List<HistorialTicketDto> Historial { get; set; } = new();
}