using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

/// <summary>Management reports. Only supervisors (SPOC, administrators) may read them.</summary>
public interface IReporteService
{
    /// <summary>
    /// Figures for the tickets opened in [desde, hasta) (UTC). <paramref name="zona"/> says where the days of the
    /// trend begin and end (UTC when omitted).
    /// </summary>
    Task<ReporteDto> GenerarAsync(UsuarioDto actor, DateTime desde, DateTime hasta, TimeZoneInfo? zona = null);
}
