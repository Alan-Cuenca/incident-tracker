using System.Globalization;
using IncidentTracker.Application.Interfaces;

namespace IncidentTracker.Application.Services;

/// <summary>Working days and hours, in the local time of the organization, plus its holidays.</summary>
public class HorarioLaboralOptions
{
    /// <summary>Start of the working day, local time (default 08:00).</summary>
    public TimeSpan Inicio { get; set; } = TimeSpan.FromHours(8);
    /// <summary>End of the working day, local time (default 17:00).</summary>
    public TimeSpan Fin { get; set; } = TimeSpan.FromHours(17);
    /// <summary>Working days of the week; empty means Monday to Friday. (Left empty by default so a configured list replaces it instead of adding to it.)</summary>
    public List<DayOfWeek> Dias { get; set; } = [];
    /// <summary>Local time minus UTC (default -05:00, Ecuador).</summary>
    public TimeSpan UtcOffset { get; set; } = TimeSpan.FromHours(-5);
    /// <summary>Days off, as yyyy-MM-dd.</summary>
    public List<string> Festivos { get; set; } = [];
}

public class HorarioLaboral : IHorarioLaboral
{
    private readonly TimeSpan _inicio;
    private readonly TimeSpan _fin;
    private readonly TimeSpan _offset;
    private readonly HashSet<DayOfWeek> _dias;
    private readonly HashSet<DateTime> _festivos;

    public HorarioLaboral(HorarioLaboralOptions? opciones = null)
    {
        opciones ??= new HorarioLaboralOptions();
        if (opciones.Inicio < TimeSpan.Zero || opciones.Fin > TimeSpan.FromHours(24) || opciones.Inicio >= opciones.Fin)
            throw new ArgumentException("El horario laboral necesita un inicio anterior al fin, dentro del mismo día.", nameof(opciones));

        _inicio = opciones.Inicio;
        _fin = opciones.Fin;
        _offset = opciones.UtcOffset;
        _dias = (opciones.Dias.Count == 0
            ? [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]
            : opciones.Dias).ToHashSet();
        _festivos = opciones.Festivos
            .Select(f => DateTime.TryParseExact(f, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d.Date
                : throw new ArgumentException($"Festivo no válido: «{f}» (usa yyyy-MM-dd).", nameof(opciones)))
            .ToHashSet();

    }

    public DateTime Sumar(DateTime desdeUtc, TimeSpan duracion)
    {
        if (duracion <= TimeSpan.Zero)
            return desdeUtc;

        var t = SiguienteMomentoLaborable(ALocal(desdeUtc));
        var restante = duracion;
        while (true)
        {
            var disponible = t.Date + _fin - t;
            if (restante <= disponible)
                return AUtc(t + restante);

            restante -= disponible;
            t = InicioDelSiguienteDiaLaborable(t.Date.AddDays(1));
        }
    }

    public TimeSpan Entre(DateTime desdeUtc, DateTime hastaUtc)
    {
        var a = ALocal(desdeUtc);
        var b = ALocal(hastaUtc);
        if (b <= a)
            return TimeSpan.Zero;

        var total = TimeSpan.Zero;
        for (var dia = a.Date; dia <= b.Date; dia = dia.AddDays(1))
        {
            if (!EsLaborable(dia))
                continue;
            var desde = Max(a, dia + _inicio);
            var hasta = Min(b, dia + _fin);
            if (hasta > desde)
                total += hasta - desde;
        }
        return total;
    }

    private bool EsLaborable(DateTime dia) => _dias.Contains(dia.DayOfWeek) && !_festivos.Contains(dia.Date);

    /// <summary>The given moment if it is inside working hours, else the next opening.</summary>
    private DateTime SiguienteMomentoLaborable(DateTime t)
    {
        if (EsLaborable(t.Date))
        {
            if (t.TimeOfDay < _inicio) return t.Date + _inicio;
            if (t.TimeOfDay < _fin) return t;
        }
        return InicioDelSiguienteDiaLaborable(t.Date.AddDays(1));
    }

    private DateTime InicioDelSiguienteDiaLaborable(DateTime dia)
    {
        for (var i = 0; i < 3660; i++, dia = dia.AddDays(1))
            if (EsLaborable(dia))
                return dia + _inicio;
        throw new InvalidOperationException("No hay días laborables en los próximos diez años.");
    }

    private DateTime ALocal(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) + _offset;
    private DateTime AUtc(DateTime local) => DateTime.SpecifyKind(local - _offset, DateTimeKind.Utc);
    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
