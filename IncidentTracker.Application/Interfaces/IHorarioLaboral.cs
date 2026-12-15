namespace IncidentTracker.Application.Interfaces;

/// <summary>The business calendar behind the SLAs that only count working hours.</summary>
public interface IHorarioLaboral
{
    /// <summary>The moment (UTC) reached after <paramref name="duracion"/> of working time, counting from <paramref name="desdeUtc"/>.</summary>
    DateTime Sumar(DateTime desdeUtc, TimeSpan duracion);

    /// <summary>The working time that fell between two moments (UTC).</summary>
    TimeSpan Entre(DateTime desdeUtc, DateTime hastaUtc);
}
