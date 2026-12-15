namespace IncidentTracker.Domain.Entities;

public class Ticket
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int UsuarioCreadorId { get; set; }
    public Usuario UsuarioCreador { get; set; } = null!;
    public int? UsuarioAsignadoId { get; set; }
    public Usuario? UsuarioAsignado { get; set; }
    public int CatalogoServicioId { get; set; }
    public CatalogoServicio CatalogoServicio { get; set; } = null!;
    public EstadoTicket Estado { get; set; } = EstadoTicket.Nuevo;
    public PrioridadTicket Prioridad { get; set; } = PrioridadTicket.Media;
    public NivelSoporte NivelActual { get; set; } = NivelSoporte.Tecnico;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaAsignacion { get; set; }
    public DateTime? FechaResolucion { get; set; }
    public DateTime? FechaVencimientoSLA { get; set; }
    /// <summary>When the first answer from support is due (SLA response time).</summary>
    public DateTime? FechaVencimientoRespuesta { get; set; }
    /// <summary>When support first acted on the ticket (a user other than the requester); null until then.</summary>
    public DateTime? FechaPrimeraRespuesta { get; set; }
    /// <summary>The resolution SLA expired and was handled (notified / escalated); keeps the monitor from repeating it.</summary>
    public bool SlaVencidoNotificado { get; set; }
    /// <summary>The first-response SLA expired and was notified.</summary>
    public bool RespuestaVencidaNotificada { get; set; }
    public string? NotasInternas { get; set; }
    public string? SolucionAplicada { get; set; }
    public int ContadorEscalamiento { get; set; } = 0;
    public bool EsRecurrente { get; set; } = false;
    public string? HashProblema { get; set; } // Para detectar problemas similares
    
    // Relaciones
    public List<HistorialTicket> Historial { get; set; } = new();
    public List<ArticuloBDC> ArticulosRelacionados { get; set; } = new();
}
