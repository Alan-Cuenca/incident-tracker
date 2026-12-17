using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class ReporteService : IReporteService
{
    /// <summary>A report covers at most this many days, so it cannot load the whole history at once.</summary>
    public const int MaxDias = 366;

    private readonly ITicketRepository _tickets;

    public ReporteService(ITicketRepository tickets) => _tickets = tickets;

    public async Task<ReporteDto> GenerarAsync(UsuarioDto actor, DateTime desde, DateTime hasta, TimeZoneInfo? zona = null)
    {
        if (!actor.EsSupervisor)
            throw new AccesoDenegadoException();
        if (hasta <= desde)
            throw new DomainException("La fecha final debe ser posterior a la inicial");
        if ((hasta - desde).TotalDays > MaxDias)
            throw new DomainException($"El período no puede superar {MaxDias} días");

        var tickets = (await _tickets.GetCreadosEntreAsync(desde, hasta)).ToList();
        var ahora = DateTime.UtcNow;

        var reporte = new ReporteDto
        {
            Desde = desde,
            Hasta = hasta,
            Total = tickets.Count,
            Abiertos = tickets.Count(Abierto),
            Resueltos = tickets.Count(Resuelto),
            Cancelados = tickets.Count(t => t.Estado == EstadoTicket.Cancelado),
            SlaCumplidos = tickets.Count(t => CumpleSla(t, ahora) == true),
            SlaIncumplidos = tickets.Count(t => CumpleSla(t, ahora) == false),
            HorasMediasResolucion = Media(tickets.Where(Resuelto).Where(t => t.FechaResolucion is not null)
                .Select(t => (t.FechaResolucion!.Value - t.FechaCreacion).TotalHours)),
            HorasMediasPrimeraRespuesta = Media(tickets.Where(t => t.FechaPrimeraRespuesta is not null)
                .Select(t => (t.FechaPrimeraRespuesta!.Value - t.FechaCreacion).TotalHours))
        };

        reporte.PorServicio = Agrupar(tickets, t => t.CatalogoServicio?.Nombre ?? "(sin servicio)", ahora)
            .OrderByDescending(f => f.Total).ThenBy(f => f.Nombre).ToList();
        reporte.PorAgente = Agrupar(tickets, t => t.UsuarioAsignado is null ? "(sin asignar)" : $"{t.UsuarioAsignado.Nombres} {t.UsuarioAsignado.Apellidos}".Trim(), ahora)
            .OrderByDescending(f => f.Total).ThenBy(f => f.Nombre).ToList();
        reporte.PorPrioridad = Agrupar(tickets, t => t.Prioridad.ToString(), ahora)
            .OrderByDescending(f => Enum.Parse<PrioridadTicket>(f.Nombre)).ToList();
        reporte.PorEstado = Agrupar(tickets, t => t.Estado.ToString(), ahora)
            .OrderBy(f => Enum.Parse<EstadoTicket>(f.Nombre)).ToList();
        (reporte.Granularidad, reporte.Tendencia) = CalcularTendencia(tickets, desde, hasta, zona ?? TimeZoneInfo.Utc);
        return reporte;
    }

    /// <summary>A period of up to this many days is shown day by day; a longer one, week by week.</summary>
    public const int MaxDiasPorDia = 31;

    private static (GranularidadTendencia, List<ReportePuntoDto>) CalcularTendencia(
        List<Ticket> tickets, DateTime desde, DateTime hasta, TimeZoneInfo zona)
    {
        DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zona);

        var primerDia = Local(desde).Date;
        var ultimoDia = Local(hasta.AddTicks(-1)).Date;
        var granularidad = (ultimoDia - primerDia).Days + 1 <= MaxDiasPorDia ? GranularidadTendencia.Dia : GranularidadTendencia.Semana;

        DateTime Inicio(DateTime dia) => granularidad == GranularidadTendencia.Dia
            ? dia
            : dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7)); // back to the Monday

        var puntos = new Dictionary<DateTime, ReportePuntoDto>();
        var paso = granularidad == GranularidadTendencia.Dia ? 1 : 7;
        for (var inicio = Inicio(primerDia); inicio <= ultimoDia; inicio = inicio.AddDays(paso))
            puntos[inicio] = new ReportePuntoDto { Inicio = inicio };

        foreach (var t in tickets)
        {
            if (puntos.TryGetValue(Inicio(Local(t.FechaCreacion).Date), out var creado))
                creado.Creados++;
            // What was resolved after the period ended falls outside the chart.
            if (Resuelto(t) && t.FechaResolucion is DateTime resuelto && puntos.TryGetValue(Inicio(Local(resuelto).Date), out var resuelta))
                resuelta.Resueltos++;
        }
        return (granularidad, puntos.Values.OrderBy(p => p.Inicio).ToList());
    }

    private static List<ReporteFilaDto> Agrupar(IEnumerable<Ticket> tickets, Func<Ticket, string> clave, DateTime ahora) =>
        tickets.GroupBy(clave).Select(g => new ReporteFilaDto
        {
            Nombre = g.Key,
            Total = g.Count(),
            Abiertos = g.Count(Abierto),
            Resueltos = g.Count(Resuelto),
            SlaIncumplidos = g.Count(t => CumpleSla(t, ahora) == false),
            HorasMediasResolucion = Media(g.Where(Resuelto).Where(t => t.FechaResolucion is not null)
                .Select(t => (t.FechaResolucion!.Value - t.FechaCreacion).TotalHours))
        }).ToList();

    private static bool Abierto(Ticket t) => t.Estado is not (EstadoTicket.Resuelto or EstadoTicket.Cerrado or EstadoTicket.Cancelado);
    private static bool Resuelto(Ticket t) => t.Estado is EstadoTicket.Resuelto or EstadoTicket.Cerrado;

    /// <summary>
    /// True: resolved within its deadline. False: resolved late, or still open past its deadline.
    /// Null: nothing to judge yet (open within the deadline, waiting for the requester, cancelled, no SLA).
    /// </summary>
    private static bool? CumpleSla(Ticket t, DateTime ahora)
    {
        if (t.FechaVencimientoSLA is not DateTime vence || t.Estado == EstadoTicket.Cancelado)
            return null;
        if (Resuelto(t))
            return t.FechaResolucion is DateTime resuelto ? resuelto <= vence : null;
        if (t.FechaInicioPausaSla is not null)
            return null;
        return ahora > vence ? false : null;
    }

    private static double? Media(IEnumerable<double> valores)
    {
        var lista = valores.ToList();
        return lista.Count == 0 ? null : Math.Round(lista.Average(), 1);
    }
}
