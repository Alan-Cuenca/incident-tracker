using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class TicketServiceTests
{
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly IUsuarioRepository _usuarios = Substitute.For<IUsuarioRepository>();
    private readonly ICatalogoServicioRepository _catalogos = Substitute.For<ICatalogoServicioRepository>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly ISlaRepository _slas = Substitute.For<ISlaRepository>();
    private readonly TicketService _sut;

    public TicketServiceTests()
    {
        // Repositories echo back whatever they are asked to persist.
        _tickets.CreateAsync(Arg.Any<Ticket>()).Returns(c => c.Arg<Ticket>());
        _tickets.UpdateAsync(Arg.Any<Ticket>()).Returns(c => c.Arg<Ticket>());
        // Any user id resolves to an active user, unless a test says otherwise.
        _usuarios.GetByIdAsync(Arg.Any<int>()).Returns(c => new Usuario { Id = c.Arg<int>(), Nombres = "Agente", Apellidos = c.Arg<int>().ToString() });
        _sut = new TicketService(_tickets, _usuarios, _catalogos, _notifications, new CreateTicketDtoValidator(), new InProcessUnitOfWork(), _slas, new HorarioLaboral());
    }

    private static Ticket NewTicket(int id = 1, NivelSoporte nivel = NivelSoporte.Tecnico) => new()
    {
        Id = id,
        Titulo = "No hay internet",
        Descripcion = "La red del laboratorio no responde",
        UsuarioCreadorId = 10,
        CatalogoServicioId = 1,
        NivelActual = nivel
    };

    // ---------- CreateAsync ----------

    [Fact]
    public async Task Create_Throws_WhenServiceCatalogDoesNotExist()
    {
        _catalogos.GetByIdAsync(99).Returns((CatalogoServicio?)null);

        await Assert.ThrowsAsync<TicketValidationException>(() =>
            _sut.CreateAsync(new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = 99 }, 10));
        await _tickets.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Theory]
    [InlineData("", "descripcion", 1, "título")]
    [InlineData("   ", "descripcion", 1, "título")]
    [InlineData("titulo", "", 1, "descripción")]
    [InlineData("titulo", "descripcion", 0, "servicio")]
    public async Task Create_Throws_AndSavesNothing_WhenTheDtoIsInvalid(string titulo, string descripcion, int catalogoId, string campo)
    {
        var ex = await Assert.ThrowsAsync<TicketValidationException>(() =>
            _sut.CreateAsync(new CreateTicketDto { Titulo = titulo, Descripcion = descripcion, CatalogoServicioId = catalogoId }, 10));

        Assert.Contains(campo, ex.Message, StringComparison.OrdinalIgnoreCase);
        await _tickets.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Create_AssignsTheTicketToTheNextFirstTierAgent()
    {
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio { Id = 1, SLA = new SLA { TiempoResolucionHoras = 8 } });
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico).Returns(new Usuario { Id = 7 });
        // The repository hands back the stored ticket when the service reloads it to assign it.
        _tickets.CreateAsync(Arg.Any<Ticket>()).Returns(c => { var t = c.Arg<Ticket>(); t.Id = 42; _tickets.GetByIdAsync(42).Returns(t); return t; });

        var dto = await _sut.CreateAsync(
            new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = 1 }, 10);

        Assert.Equal(EstadoTicket.Asignado, dto.Estado);
        Assert.Equal(7, dto.UsuarioAsignadoId);
        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, 1);
    }

    [Fact]
    public async Task Create_LeavesTheTicketNew_WhenNoAgentIsAvailable()
    {
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio { Id = 1, SLA = new SLA { TiempoResolucionHoras = 8 } });
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico).Returns((Usuario?)null);

        var dto = await _sut.CreateAsync(
            new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = 1 }, 10);

        Assert.Equal(EstadoTicket.Nuevo, dto.Estado);
        Assert.Null(dto.UsuarioAsignadoId);
        await _usuarios.DidNotReceiveWithAnyArgs().ActualizarCargaTrabajoAsync(default, default);
    }

    [Fact]
    public async Task Create_SetsSlaDeadline_InitialState_AndHistory()
    {
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio
        {
            Id = 1,
            Nombre = "Red",
            SLA = new SLA { TiempoResolucionHoras = 24 }
        });

        var dto = await _sut.CreateAsync(
            new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = 1, Prioridad = PrioridadTicket.Alta },
            usuarioCreadorId: 10);

        Assert.Equal(EstadoTicket.Nuevo, dto.Estado);
        Assert.Equal(NivelSoporte.Tecnico, dto.NivelActual);
        Assert.Equal(PrioridadTicket.Alta, dto.Prioridad);
        Assert.Equal(dto.FechaCreacion.AddHours(24), dto.FechaVencimientoSLA);
        await _tickets.Received(1).UpdateAsync(Arg.Is<Ticket>(t =>
            t.Historial.Count == 1 && t.Historial[0].Accion == TipoAccionTicket.Creacion));
    }

    // ---------- Escalamiento ----------

    [Theory]
    [InlineData(NivelSoporte.Tecnico, NivelSoporte.Experto)]
    [InlineData(NivelSoporte.Experto, NivelSoporte.Proveedor)]
    public async Task Escalar_MovesToNextLevel_AndRecordsThePreviousOne(NivelSoporte desde, NivelSoporte hacia)
    {
        var ticket = NewTicket(nivel: desde);
        _tickets.GetByIdAsync(1).Returns(ticket);
        _usuarios.GetSiguienteParaAsignacionAsync(hacia).Returns(new Usuario { Id = 7 });

        await _sut.EscalarAsync(1, usuarioId: 10, motivo: "no se resuelve");

        Assert.Equal(hacia, ticket.NivelActual);
        Assert.Equal(1, ticket.ContadorEscalamiento);
        var escalamiento = ticket.Historial.Single(h => h.Accion == TipoAccionTicket.Escalamiento);
        // Regression: ValorAnterior used to be overwritten with the NEW level.
        Assert.Equal(desde.ToString(), escalamiento.ValorAnterior);
        Assert.Equal(hacia.ToString(), escalamiento.ValorNuevo);
    }

    [Fact]
    public async Task Escalar_Throws_WhenAlreadyAtProviderLevel()
    {
        _tickets.GetByIdAsync(1).Returns(NewTicket(nivel: NivelSoporte.Proveedor));

        await Assert.ThrowsAsync<AsignacionException>(() => _sut.EscalarAsync(1, 10, "x"));
    }

    // ---------- Asignacion ----------

    [Fact]
    public async Task AsignarAutomatico_Throws_WhenNobodyIsAvailable()
    {
        _tickets.GetByIdAsync(1).Returns(NewTicket());
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico).Returns((Usuario?)null);

        await Assert.ThrowsAsync<AsignacionException>(() => _sut.AsignarAutomaticoAsync(1));
    }

    [Fact]
    public async Task Asignar_UpdatesState_Workload_AndNotifies()
    {
        var ticket = NewTicket();
        _tickets.GetByIdAsync(1).Returns(ticket);

        var dto = await _sut.AsignarAsync(1, usuarioAsignadoId: 7, usuarioAsignadorId: 3);

        Assert.Equal(EstadoTicket.Asignado, dto.Estado);
        Assert.Equal(7, dto.UsuarioAsignadoId);
        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, 1);
        await _notifications.Received(1).EnviarNotificacionTicketAsignadoAsync(1, 7);
    }

    // ---------- Resolucion ----------

    [Fact]
    public async Task Resolver_ReleasesWorkload_OfTheAssignee()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        _tickets.GetByIdAsync(1).Returns(ticket);

        var dto = await _sut.ResolverAsync(1, "reinicio del switch", usuarioId: 7);

        Assert.Equal(EstadoTicket.Resuelto, dto.Estado);
        Assert.NotNull(dto.FechaResolucion);
        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, -1);
    }

    [Fact]
    public async Task Resolver_DoesNotCrash_WhenTicketWasNeverAssigned()
    {
        // Regression: used to throw InvalidOperationException on UsuarioAsignadoId!.Value
        _tickets.GetByIdAsync(1).Returns(NewTicket());

        var dto = await _sut.ResolverAsync(1, "resuelto por el usuario", usuarioId: 10);

        Assert.Equal(EstadoTicket.Resuelto, dto.Estado);
        await _usuarios.DidNotReceiveWithAnyArgs().ActualizarCargaTrabajoAsync(default, default);
    }

    [Fact]
    public async Task CambiarEstado_RecordsBothStatesInHistory()
    {
        var ticket = NewTicket();
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, usuarioId: 7);

        var entrada = ticket.Historial.Single();
        Assert.Equal(TipoAccionTicket.CambioEstado, entrada.Accion);
        Assert.Equal(nameof(EstadoTicket.Nuevo), entrada.ValorAnterior);
        Assert.Equal(nameof(EstadoTicket.EnProgreso), entrada.ValorNuevo);
    }

    [Fact]
    public async Task Cerrar_Throws_WhenTicketDoesNotExist()
    {
        _tickets.GetByIdAsync(404).Returns((Ticket?)null);

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.CerrarAsync(404, 1));
    }

    [Fact]
    public async Task Asignar_Throws_WhenTheAssigneeDoesNotExistOrIsInactive()
    {
        var ticket = NewTicket();
        _tickets.GetByIdAsync(1).Returns(ticket);
        _usuarios.GetByIdAsync(404).Returns((Usuario?)null);
        _usuarios.GetByIdAsync(8).Returns(new Usuario { Id = 8, EsActivo = false });

        await Assert.ThrowsAsync<AsignacionException>(() => _sut.AsignarAsync(1, 404, 3));
        await Assert.ThrowsAsync<AsignacionException>(() => _sut.AsignarAsync(1, 8, 3));
        await _tickets.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
        await _usuarios.DidNotReceiveWithAnyArgs().ActualizarCargaTrabajoAsync(default, default);
    }

    [Fact]
    public async Task Asignar_RecordsWhoWasAssigned_ByName_AndWhetherItWasAutomatic()
    {
        var ticket = NewTicket();
        _tickets.GetByIdAsync(1).Returns(ticket);
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Nombres = "Tomás", Apellidos = "Nivel1" });

        await _sut.AsignarAsync(1, 7, usuarioAsignadorId: 3);
        await _sut.AsignarAsync(1, 7, usuarioAsignadorId: null);

        var descripciones = ticket.Historial.Select(h => h.Descripcion).ToList();
        Assert.Equal("Ticket asignado a Tomás Nivel1", descripciones[0]);
        Assert.Equal("Ticket asignado automáticamente a Tomás Nivel1", descripciones[1]);
    }

    // ---------- Carga de trabajo ----------

    [Fact]
    public async Task Escalar_ReleasesWorkload_OfThePreviousAssignee()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 5;
        ticket.Estado = EstadoTicket.Asignado;
        _tickets.GetByIdAsync(1).Returns(ticket);
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Experto).Returns(new Usuario { Id = 7 });

        await _sut.EscalarAsync(1, usuarioId: 10, motivo: "no se resuelve");

        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(5, -1);
        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, 1);
    }

    [Fact]
    public async Task Asignar_ReleasesWorkload_OfThePreviousAssignee_WhenReassigned()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 5;
        ticket.Estado = EstadoTicket.Asignado;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.AsignarAsync(1, usuarioAsignadoId: 7, usuarioAsignadorId: 3);

        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(5, -1);
        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, 1);
    }

    [Fact]
    public async Task Asignar_DoesNotTouchWorkload_WhenAssignedToTheSameUserAgain()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        ticket.Estado = EstadoTicket.Asignado;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.AsignarAsync(1, usuarioAsignadoId: 7, usuarioAsignadorId: 3);

        await _usuarios.DidNotReceiveWithAnyArgs().ActualizarCargaTrabajoAsync(default, default);
    }

    [Fact]
    public async Task Cerrar_ReleasesWorkload_WhenTicketWasNeverResolved()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        ticket.Estado = EstadoTicket.EnProgreso;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.CerrarAsync(1, usuarioId: 7);

        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, -1);
    }

    [Fact]
    public async Task Cerrar_DoesNotReleaseWorkloadTwice_AfterResolver()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        ticket.Estado = EstadoTicket.Asignado;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.ResolverAsync(1, "reinicio", usuarioId: 7);
        await _sut.CerrarAsync(1, usuarioId: 7);

        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, -1);
    }

    [Theory]
    [InlineData(EstadoTicket.Resuelto)]
    [InlineData(EstadoTicket.Cerrado)]
    [InlineData(EstadoTicket.Cancelado)]
    public async Task CambiarEstado_ToAFinalState_ReleasesWorkload(EstadoTicket final)
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        ticket.Estado = EstadoTicket.EnProgreso;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.CambiarEstadoAsync(1, final, usuarioId: 7);

        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, -1);
    }

    [Fact]
    public async Task CambiarEstado_ReopeningAResolvedTicket_TakesTheWorkloadBack()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        ticket.Estado = EstadoTicket.Resuelto;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, usuarioId: 7);

        await _usuarios.Received(1).ActualizarCargaTrabajoAsync(7, 1);
    }

    // ---------- Autor de las acciones del sistema ----------

    [Fact]
    public async Task AsignarAutomatico_RecordsTheSystem_NotTheAssignee_AsAuthor()
    {
        var ticket = NewTicket();
        _tickets.GetByIdAsync(1).Returns(ticket);
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico).Returns(new Usuario { Id = 7 });

        await _sut.AsignarAutomaticoAsync(1);

        var entrada = ticket.Historial.Single(h => h.Accion == TipoAccionTicket.Asignacion);
        Assert.Null(entrada.UsuarioId);
    }

    [Fact]
    public async Task ProcesarVencidos_AutoEscalation_IsNotAttributedToUserZero()
    {
        var critico = NewTicket(1); critico.Prioridad = PrioridadTicket.Critica;
        _tickets.GetVencidosSLAAsync().Returns(new[] { critico });
        _tickets.GetByIdAsync(1).Returns(critico);
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Experto).Returns(new Usuario { Id = 7 });

        await _sut.ProcesarTicketsVencidosAsync();

        var escalamiento = critico.Historial.Single(h => h.Accion == TipoAccionTicket.Escalamiento);
        Assert.Null(escalamiento.UsuarioId);
    }

    [Fact]
    public async Task ProcesarVencidos_IgnoresTicketsThatAreNoLongerOpen()
    {
        var resuelto = NewTicket(1); resuelto.Prioridad = PrioridadTicket.Critica; resuelto.Estado = EstadoTicket.Resuelto;
        _tickets.GetVencidosSLAAsync().Returns(new[] { resuelto });
        _tickets.GetByIdAsync(1).Returns(resuelto);

        await _sut.ProcesarTicketsVencidosAsync();

        Assert.Equal(NivelSoporte.Tecnico, resuelto.NivelActual);
        await _notifications.DidNotReceiveWithAnyArgs().EnviarNotificacionSLAVencidoAsync(default);
    }

    // ---------- Huella del problema ----------

    [Fact]
    public async Task Create_ProducesTheSameFingerprint_WhenKeywordsComeInADifferentOrder()
    {
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio { Id = 1, SLA = new SLA { TiempoResolucionHoras = 8 } });

        var a = await CrearHash("Impresora oficina", "Atasco papel bandeja");
        var b = await CrearHash("Bandeja papel", "Atasco impresora oficina");
        var distinta = await CrearHash("Monitor roto", "Pantalla parpadea constantemente");

        Assert.Equal(a, b);
        Assert.NotEqual(a, distinta);

        async Task<string?> CrearHash(string titulo, string descripcion)
        {
            await _sut.CreateAsync(new CreateTicketDto { Titulo = titulo, Descripcion = descripcion, CatalogoServicioId = 1 }, 10);
            return _tickets.ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(ITicketRepository.CreateAsync))
                .Select(c => ((Ticket)c.GetArguments()[0]!).HashProblema)
                .Last();
        }
    }

    // ---------- Tickets cerrados / cancelados ----------

    [Theory]
    [InlineData(EstadoTicket.Cerrado)]
    [InlineData(EstadoTicket.Cancelado)]
    public async Task ClosedTicket_RejectsEveryMutation(EstadoTicket estado)
    {
        var ticket = NewTicket();
        ticket.Estado = estado;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.AsignarAsync(1, 7, 3));
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.EscalarAsync(1, 10, "x"));
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.ResolverAsync(1, "x", 10));
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.CerrarAsync(1, 10));
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 10));
        await _tickets.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
    }

    [Fact]
    public async Task Resolver_Throws_WhenTicketIsAlreadyResolved()
    {
        var ticket = NewTicket();
        ticket.UsuarioAsignadoId = 7;
        ticket.Estado = EstadoTicket.Resuelto;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.ResolverAsync(1, "otra vez", 7));
        await _usuarios.DidNotReceiveWithAnyArgs().ActualizarCargaTrabajoAsync(default, default);
    }

    // ---------- Recurrentes y SLA ----------

    [Fact]
    public async Task DetectarRecurrentes_Flags_GroupsOfThreeOrMore_WithSameHash()
    {
        var iguales = Enumerable.Range(1, 3).Select(i => { var t = NewTicket(i); t.HashProblema = "A"; return t; }).ToList();
        var distinto = NewTicket(9); distinto.HashProblema = "B";
        var otro = NewTicket(10); otro.HashProblema = "A";
        _tickets.GetAllAsync().Returns(iguales.Append(distinto).Append(otro).ToList());

        var resultado = (await _sut.DetectarRecurrentesAsync()).ToList();

        // 3 + 1 tickets share hash "A" (four in total), "B" is alone.
        Assert.Equal(4, resultado.Count);
        Assert.All(resultado, r => Assert.True(r.EsRecurrente));
        Assert.False(distinto.EsRecurrente);
        await _notifications.Received(4).EnviarNotificacionProblemaRecurrenteAsync(Arg.Any<int>());
    }

    [Fact]
    public async Task ProcesarVencidos_EscalatesOnlyCriticalOrUrgent()
    {
        var critico = NewTicket(1); critico.Prioridad = PrioridadTicket.Critica;
        var bajo = NewTicket(2); bajo.Prioridad = PrioridadTicket.Baja;
        _tickets.GetVencidosSLAAsync().Returns(new[] { critico, bajo });
        _tickets.GetByIdAsync(1).Returns(critico);
        _tickets.GetByIdAsync(2).Returns(bajo);
        _usuarios.GetSiguienteParaAsignacionAsync(NivelSoporte.Experto).Returns(new Usuario { Id = 7 });

        await _sut.ProcesarTicketsVencidosAsync();

        Assert.Equal(NivelSoporte.Experto, critico.NivelActual);
        Assert.Equal(NivelSoporte.Tecnico, bajo.NivelActual);
        await _notifications.Received(1).EnviarNotificacionSLAVencidoAsync(1);
        await _notifications.Received(1).EnviarNotificacionSLAVencidoAsync(2);
    }

    [Fact]
    public async Task ProcesarVencidos_Survives_WhenCriticalTicketIsAlreadyAtTopLevel()
    {
        var critico = NewTicket(1, NivelSoporte.Proveedor); critico.Prioridad = PrioridadTicket.Urgente;
        _tickets.GetVencidosSLAAsync().Returns(new[] { critico });
        _tickets.GetByIdAsync(1).Returns(critico);

        var ex = await Record.ExceptionAsync(() => _sut.ProcesarTicketsVencidosAsync());

        Assert.Null(ex);
    }

    // ---------- SLA por prioridad y primera respuesta ----------

    [Fact]
    public async Task Create_UsesTheSlaOfTheTicketPriority_WhenOneIsDefined()
    {
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio { Id = 1, SLA = new SLA { TiempoRespuestaHoras = 4, TiempoResolucionHoras = 24 } });
        _slas.GetActivoPorPrioridadAsync(PrioridadTicket.Urgente).Returns(new SLA { TiempoRespuestaHoras = 1, TiempoResolucionHoras = 2 });

        var dto = await _sut.CreateAsync(new CreateTicketDto { Titulo = "Caída total", Descripcion = "Nada funciona ahora", CatalogoServicioId = 1, Prioridad = PrioridadTicket.Urgente }, 10);

        Assert.Equal(dto.FechaCreacion.AddHours(2), dto.FechaVencimientoSLA);
        Assert.Equal(dto.FechaCreacion.AddHours(1), dto.FechaVencimientoRespuesta);
    }

    [Fact]
    public async Task Create_FallsBackToTheCatalogSla_WhenThePriorityHasNone()
    {
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio { Id = 1, SLA = new SLA { TiempoRespuestaHoras = 4, TiempoResolucionHoras = 24 } });

        var dto = await _sut.CreateAsync(new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = 1 }, 10);

        Assert.Equal(dto.FechaCreacion.AddHours(24), dto.FechaVencimientoSLA);
        Assert.Equal(dto.FechaCreacion.AddHours(4), dto.FechaVencimientoRespuesta);
    }

    [Fact]
    public async Task SupportAction_StopsTheResponseClock_ButTheRequestersOwnActionDoesNot()
    {
        var ticket = NewTicket(1); // requester is user 10
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 10);
        Assert.Null(ticket.FechaPrimeraRespuesta);

        await _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 20);
        Assert.NotNull(ticket.FechaPrimeraRespuesta);
    }

    [Fact]
    public async Task AutomaticAssignment_DoesNotCountAsAFirstResponse()
    {
        var ticket = NewTicket(1);
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.AsignarAsync(1, 20, null);

        Assert.Null(ticket.FechaPrimeraRespuesta);
    }

    [Fact]
    public async Task ProcesarVencidos_NotifiesAnExpiredTicketOnlyOnce()
    {
        var bajo = NewTicket(1); bajo.Prioridad = PrioridadTicket.Baja;
        _tickets.GetVencidosSLAAsync().Returns(_ => new[] { bajo }); // the repository would filter it out the 2nd time; the flag guards anyway
        _tickets.GetByIdAsync(1).Returns(bajo);

        await _sut.ProcesarTicketsVencidosAsync();
        await _sut.ProcesarTicketsVencidosAsync();

        Assert.True(bajo.SlaVencidoNotificado);
        await _notifications.Received(1).EnviarNotificacionSLAVencidoAsync(1);
    }

    [Fact]
    public async Task ProcesarVencidos_FlagsTheTicket_EvenWhenThereIsNobodyToEscalateTo()
    {
        var critico = NewTicket(1); critico.Prioridad = PrioridadTicket.Critica;
        _tickets.GetVencidosSLAAsync().Returns(new[] { critico });
        _tickets.GetByIdAsync(1).Returns(critico);
        // No expert available: GetSiguienteParaAsignacionAsync returns null.

        var ex = await Record.ExceptionAsync(() => _sut.ProcesarTicketsVencidosAsync());

        Assert.Null(ex);
        Assert.True(critico.SlaVencidoNotificado);
    }

    [Fact]
    public async Task ProcesarVencidos_NotifiesTicketsWithoutAFirstResponseInTime()
    {
        var sinRespuesta = NewTicket(1);
        _tickets.GetRespuestaVencidaAsync().Returns(new[] { sinRespuesta });
        _tickets.GetByIdAsync(1).Returns(sinRespuesta);

        await _sut.ProcesarTicketsVencidosAsync();

        Assert.True(sinRespuesta.RespuestaVencidaNotificada);
        await _notifications.Received(1).EnviarNotificacionRespuestaVencidaAsync(1);
    }

    [Fact]
    public async Task ProcesarVencidos_DoesNotNotifyResponseExpiry_WhenSupportAlreadyAnswered()
    {
        var atendido = NewTicket(1); atendido.FechaPrimeraRespuesta = DateTime.UtcNow;
        _tickets.GetRespuestaVencidaAsync().Returns(new[] { atendido });
        _tickets.GetByIdAsync(1).Returns(atendido);

        await _sut.ProcesarTicketsVencidosAsync();

        await _notifications.DidNotReceiveWithAnyArgs().EnviarNotificacionRespuestaVencidaAsync(default);
    }

    // ---------- Unidad de trabajo ----------

    [Fact]
    public async Task Notifications_AreNotSent_WhenTheOperationFails()
    {
        var ticket = NewTicket(1);
        _tickets.GetByIdAsync(1).Returns(ticket);
        _tickets.UpdateAsync(Arg.Any<Ticket>()).Returns<Task<Ticket>>(_ => throw new InvalidOperationException("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ResolverAsync(1, "Listo", 20));

        await _notifications.DidNotReceiveWithAnyArgs().EnviarNotificacionTicketResueltoAsync(default, default);
    }

    // ---------- SLA en horario laboral y pausa ----------

    [Fact]
    public async Task Create_WithABusinessHoursSla_CountsOnlyWorkingHours()
    {
        var horario = new HorarioLaboral();
        var sut = new TicketService(_tickets, _usuarios, _catalogos, _notifications, new CreateTicketDtoValidator(), new InProcessUnitOfWork(), _slas, horario);
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio
        {
            Id = 1, SLA = new SLA { TiempoRespuestaHoras = 4, TiempoResolucionHoras = 24, UsaHorarioLaboral = true }
        });

        var dto = await sut.CreateAsync(new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = 1 }, 10);

        Assert.True(dto.UsaHorarioLaboral);
        Assert.Equal(horario.Sumar(dto.FechaCreacion, TimeSpan.FromHours(24)), dto.FechaVencimientoSLA);
        Assert.Equal(horario.Sumar(dto.FechaCreacion, TimeSpan.FromHours(4)), dto.FechaVencimientoRespuesta);
        Assert.True(dto.FechaVencimientoSLA > dto.FechaCreacion.AddHours(24) - TimeSpan.FromSeconds(1)); // never earlier than wall-clock
    }

    [Fact]
    public async Task Pause_WaitingForTheRequester_StopsTheClock()
    {
        var ticket = NewTicket(1);
        _tickets.GetByIdAsync(1).Returns(ticket);

        var dto = await _sut.CambiarEstadoAsync(1, EstadoTicket.PendienteUsuario, 7);

        Assert.NotNull(ticket.FechaInicioPausaSla);
        Assert.True(dto.SlaEnPausa);
    }

    [Fact]
    public async Task Pause_ResumingPushesTheDeadlinesBackByTheTimeStopped()
    {
        var vence = DateTime.UtcNow.AddHours(5);
        var responde = DateTime.UtcNow.AddHours(1);
        var ticket = NewTicket(1);
        ticket.Estado = EstadoTicket.PendienteUsuario;
        ticket.FechaInicioPausaSla = DateTime.UtcNow.AddHours(-3);
        ticket.FechaVencimientoSLA = vence;
        ticket.FechaVencimientoRespuesta = responde;
        _tickets.GetByIdAsync(1).Returns(ticket);

        var dto = await _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 7);

        Assert.Null(ticket.FechaInicioPausaSla);
        Assert.False(dto.SlaEnPausa);
        Assert.InRange((ticket.FechaVencimientoSLA!.Value - vence).TotalHours, 2.99, 3.01);
        Assert.InRange((ticket.FechaVencimientoRespuesta!.Value - responde).TotalHours, 2.99, 3.01);
    }

    [Fact]
    public async Task Pause_DoesNotMoveTheResponseDeadline_OnceSupportHasAnswered()
    {
        var responde = DateTime.UtcNow.AddHours(1);
        var ticket = NewTicket(1);
        ticket.Estado = EstadoTicket.PendienteUsuario;
        ticket.FechaInicioPausaSla = DateTime.UtcNow.AddHours(-3);
        ticket.FechaVencimientoRespuesta = responde;
        ticket.FechaPrimeraRespuesta = DateTime.UtcNow.AddHours(-4);
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 7);

        Assert.Equal(responde, ticket.FechaVencimientoRespuesta);
    }

    [Fact]
    public async Task Pause_OfABusinessHoursTicket_ExtendsByWorkingTimeOnly()
    {
        // Stopped for a whole weekend plus a few working hours: only the working hours move the deadline.
        var horario = new HorarioLaboral();
        var sut = new TicketService(_tickets, _usuarios, _catalogos, _notifications, new CreateTicketDtoValidator(), new InProcessUnitOfWork(), _slas, horario);
        var inicio = DateTime.UtcNow.AddDays(-10);
        var trabajado = horario.Entre(inicio, DateTime.UtcNow);
        var vence = DateTime.UtcNow.AddDays(2);

        var ticket = NewTicket(1);
        ticket.Estado = EstadoTicket.PendienteUsuario;
        ticket.UsaHorarioLaboral = true;
        ticket.FechaInicioPausaSla = inicio;
        ticket.FechaVencimientoSLA = vence;
        _tickets.GetByIdAsync(1).Returns(ticket);

        await sut.CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 7);

        // (the service reads the clock a few milliseconds after this test did)
        Assert.InRange((ticket.FechaVencimientoSLA!.Value - horario.Sumar(vence, trabajado)).TotalSeconds, -1, 1);
        Assert.True(trabajado < TimeSpan.FromDays(10)); // not the wall-clock ten days
    }

    [Fact]
    public async Task Pause_ResolvingFromPendienteUsuarioAlsoEndsThePause()
    {
        var ticket = NewTicket(1);
        ticket.Estado = EstadoTicket.PendienteUsuario;
        ticket.FechaInicioPausaSla = DateTime.UtcNow.AddHours(-1);
        _tickets.GetByIdAsync(1).Returns(ticket);

        await _sut.ResolverAsync(1, "Listo", 20);

        Assert.Null(ticket.FechaInicioPausaSla);
    }
}
