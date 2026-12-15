namespace IncidentTracker.Application.DTOs;

/// <summary>The deadlines a new ticket of a given service and priority would get.</summary>
public class PlazoSlaDto
{
    public string SlaNombre { get; set; } = string.Empty;
    public int TiempoRespuestaHoras { get; set; }
    public int TiempoResolucionHoras { get; set; }
    /// <summary>The hours count only inside the business calendar.</summary>
    public bool UsaHorarioLaboral { get; set; }
}
