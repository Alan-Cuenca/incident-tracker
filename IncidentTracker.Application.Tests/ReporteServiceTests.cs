using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class ReporteServiceTests
{
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly ReporteService _sut;

    private static readonly UsuarioDto Spoc = new() { Id = 3, TiposRol = [TipoRol.SPOC] };
    private static readonly UsuarioDto Tecnico = new() { Id = 7, TiposRol = [TipoRol.SoporteTecnico] };

    private static readonly DateTime Desde = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Hasta = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    public ReporteServiceTests() => _sut = new ReporteService(_tickets);

    private static readonly Usuario Tomas = new() { Id = 7, Nombres = "Tomás", Apellidos = "Nivel1" };
    private static readonly CatalogoServicio Red = new() { Id = 1, Nombre = "Red e Internet" };
    private static readonly CatalogoServicio Cuentas = new() { Id = 2, Nombre = "Cuentas" };

    private static Ticket T(int id, EstadoTicket estado, CatalogoServicio servicio, double horasHastaResolver = 0, double horasPlazo = 24,
        PrioridadTicket prioridad = PrioridadTicket.Media, Usuario? agente = null, double? horasPrimeraRespuesta = null)
    {
        var creado = DateTime.UtcNow.AddDays(-30); // long ago, so an open ticket with a 24 h deadline is overdue
        var resuelto = estado is EstadoTicket.Resuelto or EstadoTicket.Cerrado;
        return new Ticket
        {
            Id = id, Estado = estado, CatalogoServicio = servicio, Prioridad = prioridad, UsuarioAsignado = agente,
            FechaCreacion = creado,
            FechaVencimientoSLA = creado.AddHours(horasPlazo),
            FechaResolucion = resuelto ? creado.AddHours(horasHastaResolver) : null,
            FechaPrimeraRespuesta = horasPrimeraRespuesta is double h ? creado.AddHours(h) : null
        };
    }

    [Fact]
    public async Task OnlySupervisorsMayReadReports()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.GenerarAsync(Tecnico, Desde, Hasta));
        await _tickets.DidNotReceiveWithAnyArgs().GetCreadosEntreAsync(default, default);
    }

    [Theory]
    [InlineData(0)]   // end == start
    [InlineData(-5)]  // end before start
    [InlineData(400)] // more than a year
    public async Task TheRangeMustBeSensible(int dias) =>
        await Assert.ThrowsAsync<DomainException>(() => _sut.GenerarAsync(Spoc, Desde, Desde.AddDays(dias)));

    [Fact]
    public async Task CountsTicketsByState()
    {
        _tickets.GetCreadosEntreAsync(Desde, Hasta).Returns(new[]
        {
            T(1, EstadoTicket.Asignado, Red), T(2, EstadoTicket.EnProgreso, Red), T(3, EstadoTicket.PendienteUsuario, Red),
            T(4, EstadoTicket.Resuelto, Red, 5), T(5, EstadoTicket.Cerrado, Red, 5), T(6, EstadoTicket.Cancelado, Red)
        });

        var r = await _sut.GenerarAsync(Spoc, Desde, Hasta);

        Assert.Equal(6, r.Total);
        Assert.Equal(3, r.Abiertos);
        Assert.Equal(2, r.Resueltos);
        Assert.Equal(1, r.Cancelados);
    }

    [Fact]
    public async Task SlaCompliance_ResolvedOnTimeVsLateVsOpenPastTheDeadline()
    {
        _tickets.GetCreadosEntreAsync(Desde, Hasta).Returns(new[]
        {
            T(1, EstadoTicket.Resuelto, Red, horasHastaResolver: 10, horasPlazo: 24),  // on time
            T(2, EstadoTicket.Cerrado, Red, horasHastaResolver: 20, horasPlazo: 24),   // on time
            T(3, EstadoTicket.Resuelto, Red, horasHastaResolver: 30, horasPlazo: 24),  // late
            T(4, EstadoTicket.Asignado, Red, horasPlazo: 24),                          // open and past its deadline
            T(5, EstadoTicket.Cancelado, Red, horasPlazo: 1)                           // cancelled: not judged
        });

        var r = await _sut.GenerarAsync(Spoc, Desde, Hasta);

        Assert.Equal(2, r.SlaCumplidos);
        Assert.Equal(2, r.SlaIncumplidos); // the late one and the overdue open one
        Assert.Equal(50.0, r.PorcentajeCumplimientoSla);
    }

    [Fact]
    public async Task APausedTicketIsNotJudgedWhileItWaitsForTheRequester()
    {
        var pausado = T(1, EstadoTicket.PendienteUsuario, Red, horasPlazo: 1);
        pausado.FechaInicioPausaSla = pausado.FechaCreacion.AddHours(0.5);
        _tickets.GetCreadosEntreAsync(Desde, Hasta).Returns(new[] { pausado });

        var r = await _sut.GenerarAsync(Spoc, Desde, Hasta);

        Assert.Equal(0, r.SlaIncumplidos);
        Assert.Null(r.PorcentajeCumplimientoSla);
    }

    [Fact]
    public async Task AveragesAreOverTheTicketsThatHaveTheData()
    {
        _tickets.GetCreadosEntreAsync(Desde, Hasta).Returns(new[]
        {
            T(1, EstadoTicket.Resuelto, Red, horasHastaResolver: 4, horasPrimeraRespuesta: 1),
            T(2, EstadoTicket.Resuelto, Red, horasHastaResolver: 8, horasPrimeraRespuesta: 3),
            T(3, EstadoTicket.Asignado, Red)
        });

        var r = await _sut.GenerarAsync(Spoc, Desde, Hasta);

        Assert.Equal(6.0, r.HorasMediasResolucion);
        Assert.Equal(2.0, r.HorasMediasPrimeraRespuesta);
    }

    [Fact]
    public async Task NoTickets_GivesEmptyFigures_NotZeroDivisions()
    {
        _tickets.GetCreadosEntreAsync(Desde, Hasta).Returns(Array.Empty<Ticket>());

        var r = await _sut.GenerarAsync(Spoc, Desde, Hasta);

        Assert.Equal(0, r.Total);
        Assert.Null(r.PorcentajeCumplimientoSla);
        Assert.Null(r.HorasMediasResolucion);
        Assert.Empty(r.PorServicio);
    }

    [Fact]
    public async Task Breakdowns_GroupAndOrderTheRows()
    {
        _tickets.GetCreadosEntreAsync(Desde, Hasta).Returns(new[]
        {
            T(1, EstadoTicket.Resuelto, Red, 4, agente: Tomas, prioridad: PrioridadTicket.Alta),
            T(2, EstadoTicket.Asignado, Red, agente: Tomas, prioridad: PrioridadTicket.Urgente),
            T(3, EstadoTicket.Nuevo, Cuentas, prioridad: PrioridadTicket.Baja)
        });

        var r = await _sut.GenerarAsync(Spoc, Desde, Hasta);

        Assert.Equal(["Red e Internet", "Cuentas"], r.PorServicio.Select(f => f.Nombre));
        Assert.Equal(2, r.PorServicio[0].Total);
        Assert.Equal(1, r.PorServicio[0].Resueltos);
        Assert.Equal(4.0, r.PorServicio[0].HorasMediasResolucion);
        Assert.Equal(["Tomás Nivel1", "(sin asignar)"], r.PorAgente.Select(f => f.Nombre));
        Assert.Equal(["Urgente", "Alta", "Baja"], r.PorPrioridad.Select(f => f.Nombre));
        Assert.Equal(["Nuevo", "Asignado", "Resuelto"], r.PorEstado.Select(f => f.Nombre));
    }
}
