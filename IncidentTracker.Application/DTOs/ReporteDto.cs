namespace IncidentTracker.Application.DTOs;

/// <summary>Figures for the tickets opened in a period.</summary>
public class ReporteDto
{
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }

    public int Total { get; set; }
    public int Abiertos { get; set; }
    /// <summary>Resuelto or Cerrado.</summary>
    public int Resueltos { get; set; }
    public int Cancelados { get; set; }

    /// <summary>Resolved on time.</summary>
    public int SlaCumplidos { get; set; }
    /// <summary>Resolved late, plus the open ones already past their deadline.</summary>
    public int SlaIncumplidos { get; set; }
    /// <summary>Share of SLA-bound tickets that met the resolution deadline (0 to 100); null when there is nothing to measure.</summary>
    public double? PorcentajeCumplimientoSla =>
        SlaCumplidos + SlaIncumplidos == 0 ? null : Math.Round(100.0 * SlaCumplidos / (SlaCumplidos + SlaIncumplidos), 1);

    /// <summary>Mean hours from opening to resolution, over the resolved tickets; null when none.</summary>
    public double? HorasMediasResolucion { get; set; }
    /// <summary>Mean hours from opening to support's first action; null when none.</summary>
    public double? HorasMediasPrimeraRespuesta { get; set; }

    public List<ReporteFilaDto> PorServicio { get; set; } = new();
    public List<ReporteFilaDto> PorAgente { get; set; } = new();
    public List<ReporteFilaDto> PorPrioridad { get; set; } = new();
    public List<ReporteFilaDto> PorEstado { get; set; } = new();
}

public class ReporteFilaDto
{
    public string Nombre { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Abiertos { get; set; }
    public int Resueltos { get; set; }
    public int SlaIncumplidos { get; set; }
    public double? HorasMediasResolucion { get; set; }
}
