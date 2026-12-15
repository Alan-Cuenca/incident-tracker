using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Security;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class TicketWorkflowTests
{
    private readonly ITicketService _tickets = Substitute.For<ITicketService>();
    private readonly IComentarioService _comentarios = Substitute.For<IComentarioService>();
    private readonly TicketWorkflow _sut;

    public TicketWorkflowTests() => _sut = new TicketWorkflow(_tickets, _comentarios);

    // ---------- Actors ----------

    private static UsuarioDto Solicitante(int id = 10) => new() { Id = id, TiposRol = [TipoRol.Solicitante] };

    private static UsuarioDto Tecnico(int id = 7) => new()
    {
        Id = id,
        TiposRol = [TipoRol.SoporteTecnico],
        PuedeEscalarTickets = true,
        NivelSoporte = Domain.Enums.NivelSoporte.Tecnico
    };

    private static UsuarioDto Proveedor(int id = 8) => new() { Id = id, TiposRol = [TipoRol.SoporteTecnico] };

    private static UsuarioDto Spoc(int id = 3) => new()
    {
        Id = id,
        TiposRol = [TipoRol.SPOC],
        PuedeAsignarTickets = true,
        PuedeEscalarTickets = true
    };

    private static TicketDto Ticket(EstadoTicket estado = EstadoTicket.Asignado, int? asignado = 7,
        NivelSoporte nivel = NivelSoporte.Tecnico) => new()
    {
        Id = 1,
        UsuarioCreadorId = 10,
        UsuarioAsignadoId = asignado,
        Estado = estado,
        NivelActual = nivel
    };

    private void ElTicketExiste(TicketDto ticket) => _tickets.GetByIdAsync(ticket.Id).Returns(ticket);

    // ---------- Visibility ----------

    [Fact]
    public async Task Get_HidesTicketsFromOtherRequesters_ButNotFromSupportStaff()
    {
        ElTicketExiste(Ticket());

        Assert.NotNull(await _sut.GetAsync(Solicitante(10), 1));
        Assert.Null(await _sut.GetAsync(Solicitante(99), 1));
        Assert.NotNull(await _sut.GetAsync(Tecnico(55), 1));
        Assert.NotNull(await _sut.GetAsync(Spoc(), 1));
    }

    [Fact]
    public async Task Listar_RequesterCanOnlySeeTheirOwnTickets()
    {
        await _sut.ListarAsync(Solicitante(10), VistaTickets.Creados);
        await _tickets.Received(1).GetByUsuarioAsync(10);

        foreach (var vista in new[] { VistaTickets.Asignados, VistaTickets.SinAsignar, VistaTickets.Todos })
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ListarAsync(Solicitante(10), vista));
    }

    [Fact]
    public async Task Listar_SupportStaffGetsEveryView()
    {
        await _sut.ListarAsync(Tecnico(7), VistaTickets.Asignados);
        await _sut.ListarAsync(Tecnico(7), VistaTickets.SinAsignar);
        await _sut.ListarAsync(Tecnico(7), VistaTickets.Todos);

        await _tickets.Received(1).GetAsignadosAsync(7);
        await _tickets.Received(1).GetSinAsignarAsync();
        await _tickets.Received(1).GetAllAsync();
    }

    // ---------- Enforcement ----------

    [Fact]
    public async Task Asignar_IsOnlyForRolesThatCanAssign()
    {
        ElTicketExiste(Ticket(asignado: null));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.AsignarAsync(Tecnico(), 1, 7));
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.AsignarAsync(Solicitante(10), 1, 7));
        await _sut.AsignarAsync(Spoc(3), 1, 7);

        await _tickets.Received(1).AsignarAsync(1, 7, 3);
    }

    [Fact]
    public async Task Resolver_IsForTheAssigneeOrASupervisor_NotForOtherAgentsOrTheRequester()
    {
        ElTicketExiste(Ticket(asignado: 7));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ResolverAsync(Tecnico(55), 1, "listo"));
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ResolverAsync(Solicitante(10), 1, "listo"));
        await _sut.ResolverAsync(Tecnico(7), 1, "  reinicio  ");
        await _sut.ResolverAsync(Spoc(3), 1, "otra");

        await _tickets.Received(1).ResolverAsync(1, "reinicio", 7);
        await _tickets.Received(1).ResolverAsync(1, "otra", 3);
    }

    [Fact]
    public async Task Resolver_RequiresASolution()
    {
        ElTicketExiste(Ticket());

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.ResolverAsync(Tecnico(7), 1, "   "));
    }

    [Fact]
    public async Task Escalar_RequiresAReason_AndAnAgentCannotEscalateSomeoneElsesTicket()
    {
        ElTicketExiste(Ticket(asignado: 7));

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.EscalarAsync(Tecnico(7), 1, ""));
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.EscalarAsync(Tecnico(55), 1, "motivo"));
        await _sut.EscalarAsync(Tecnico(7), 1, "motivo");

        await _tickets.Received(1).EscalarAsync(1, 7, "motivo");
    }

    [Fact]
    public async Task Escalar_IsNotAllowedFromTheProviderTier_EvenForASupervisor()
    {
        ElTicketExiste(Ticket(nivel: NivelSoporte.Proveedor));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.EscalarAsync(Spoc(), 1, "motivo"));
    }

    [Fact]
    public async Task Cerrar_IsForTheRequesterOfAResolvedTicket()
    {
        ElTicketExiste(Ticket(EstadoTicket.Resuelto));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.CerrarAsync(Tecnico(7), 1));
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.CerrarAsync(Solicitante(99), 1)); // cannot even see it
        await _sut.CerrarAsync(Solicitante(10), 1);

        await _tickets.Received(1).CerrarAsync(1, 10);
    }

    [Fact]
    public async Task Cerrar_IsRefused_WhileTheTicketIsStillOpen()
    {
        ElTicketExiste(Ticket(EstadoTicket.EnProgreso));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.CerrarAsync(Solicitante(10), 1));
    }

    [Fact]
    public async Task Reabrir_MovesAResolvedTicketBackToInProgress()
    {
        ElTicketExiste(Ticket(EstadoTicket.Resuelto));

        await _sut.ReabrirAsync(Solicitante(10), 1);

        await _tickets.Received(1).CambiarEstadoAsync(1, EstadoTicket.EnProgreso, 10);
    }

    [Fact]
    public async Task Cancelar_IsForTheRequesterOfAnOpenTicket()
    {
        ElTicketExiste(Ticket(EstadoTicket.Nuevo, asignado: null));

        await _sut.CancelarAsync(Solicitante(10), 1);

        await _tickets.Received(1).CambiarEstadoAsync(1, EstadoTicket.Cancelado, 10);
    }

    [Theory]
    [InlineData(EstadoTicket.Resuelto)]
    [InlineData(EstadoTicket.Cerrado)]
    [InlineData(EstadoTicket.Cancelado)]
    [InlineData(EstadoTicket.Nuevo)]
    public async Task CambiarEstado_OnlyAllowsTheWorkingStates(EstadoTicket destino)
    {
        ElTicketExiste(Ticket());

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.CambiarEstadoAsync(Tecnico(7), 1, destino));
        await _tickets.DidNotReceiveWithAnyArgs().CambiarEstadoAsync(default, default, default);
    }

    [Fact]
    public async Task CambiarEstado_WorksForTheAssignee()
    {
        ElTicketExiste(Ticket());

        await _sut.CambiarEstadoAsync(Tecnico(7), 1, EstadoTicket.PendienteUsuario);

        await _tickets.Received(1).CambiarEstadoAsync(1, EstadoTicket.PendienteUsuario, 7);
    }

    [Fact]
    public async Task AnyOperation_OnATicketTheUserCannotSee_LooksLikeANonExistentTicket()
    {
        ElTicketExiste(Ticket());

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.CancelarAsync(Solicitante(99), 1));
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.ResolverAsync(Solicitante(99), 1, "x"));
    }

    [Fact]
    public async Task Crear_UsesTheSignedInUserAsRequester()
    {
        var dto = new CreateTicketDto { Titulo = "t", Descripcion = "d", CatalogoServicioId = 1 };

        await _sut.CrearAsync(Solicitante(10), dto);

        await _tickets.Received(1).CreateAsync(dto, 10);
    }

    // ---------- Pure permission rules ----------

    [Theory]
    [InlineData(EstadoTicket.Resuelto)]
    [InlineData(EstadoTicket.Cerrado)]
    [InlineData(EstadoTicket.Cancelado)]
    public void NothingButCloseAndReopen_IsAllowedOnAFinishedTicket(EstadoTicket estado)
    {
        var ticket = Ticket(estado);
        var spoc = Spoc();

        Assert.False(TicketPermissions.PuedeAsignar(spoc, ticket));
        Assert.False(TicketPermissions.PuedeEscalar(spoc, ticket));
        Assert.False(TicketPermissions.PuedeResolver(spoc, ticket));
        Assert.False(TicketPermissions.PuedeCancelar(spoc, ticket));
        Assert.Equal(estado == EstadoTicket.Resuelto, TicketPermissions.PuedeCerrar(spoc, ticket));
    }

    [Fact]
    public void AnAgentWithoutTheEscalationFlag_CannotEscalate()
    {
        Assert.False(TicketPermissions.PuedeEscalar(Proveedor(7), Ticket(asignado: 7)));
    }

    // ---------- Comentarios ----------

    [Fact]
    public async Task Comentar_TheRequesterCanCommentOnTheirOwnTicket()
    {
        ElTicketExiste(Ticket());

        await _sut.ComentarAsync(Solicitante(10), 1, "Sigue sin funcionar");

        await _comentarios.Received(1).AgregarAsync(1, 10, "Sigue sin funcionar", false);
    }

    [Fact]
    public async Task Comentar_ARequesterCannotCommentOnSomeoneElsesTicket()
    {
        ElTicketExiste(Ticket());

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.ComentarAsync(Solicitante(11), 1, "Hola"));
        await _comentarios.DidNotReceiveWithAnyArgs().AgregarAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Comentar_NobodyCanCommentOnAClosedTicket()
    {
        ElTicketExiste(Ticket(EstadoTicket.Cerrado));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ComentarAsync(Spoc(), 1, "Hola"));
    }

    [Fact]
    public async Task Comentar_InternalNotesAreForSupportOnly()
    {
        ElTicketExiste(Ticket());

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ComentarAsync(Solicitante(10), 1, "nota", esInterno: true));
        await _sut.ComentarAsync(Tecnico(), 1, "nota", esInterno: true);

        await _comentarios.Received(1).AgregarAsync(1, 7, "nota", true);
    }

    [Fact]
    public async Task Comentarios_TheRequesterDoesNotGetInternalNotes_SupportDoes()
    {
        ElTicketExiste(Ticket());

        await _sut.ComentariosAsync(Solicitante(10), 1);
        await _sut.ComentariosAsync(Tecnico(), 1);

        await _comentarios.Received(1).ListarAsync(1, false);
        await _comentarios.Received(1).ListarAsync(1, true);
    }
}
