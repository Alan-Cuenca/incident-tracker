using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class ComentarioServiceTests
{
    private readonly IComentarioRepository _comentarios = Substitute.For<IComentarioRepository>();
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly INotificationService _notificaciones = Substitute.For<INotificationService>();
    private readonly ComentarioService _sut;

    private const int Solicitante = 10, Agente = 7, Otro = 8;

    public ComentarioServiceTests()
    {
        _comentarios.CreateAsync(Arg.Any<ComentarioTicket>()).Returns(c => c.Arg<ComentarioTicket>());
        _tickets.UpdateAsync(Arg.Any<Ticket>()).Returns(c => c.Arg<Ticket>());
        _sut = new ComentarioService(_comentarios, _tickets, _notificaciones, new InProcessUnitOfWork());
    }

    private Ticket UnTicket(EstadoTicket estado = EstadoTicket.Asignado)
    {
        var t = new Ticket { Id = 1, Titulo = "Sin red", UsuarioCreadorId = Solicitante, UsuarioAsignadoId = Agente, Estado = estado };
        _tickets.GetByIdAsync(1).Returns(t);
        return t;
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    public async Task Agregar_RejectsEmptyText(string texto)
    {
        UnTicket();
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.AgregarAsync(1, Agente, texto, false));
        await _comentarios.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Agregar_RejectsTextOverTheLimit()
    {
        UnTicket();
        await Assert.ThrowsAsync<TicketValidationException>(() =>
            _sut.AgregarAsync(1, Agente, new string('a', ComentarioService.MaxLength + 1), false));
    }

    [Theory]
    [InlineData(EstadoTicket.Cerrado)]
    [InlineData(EstadoTicket.Cancelado)]
    public async Task Agregar_RejectsFinishedTickets(EstadoTicket estado)
    {
        UnTicket(estado);
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.AgregarAsync(1, Agente, "Hola", false));
    }

    [Fact]
    public async Task Agregar_RejectsAMissingTicket()
    {
        _tickets.GetByIdAsync(99).Returns((Ticket?)null);
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.AgregarAsync(99, Agente, "Hola", false));
    }

    [Fact]
    public async Task Agregar_StoresTheTrimmedCommentAndLeavesAHistoryEntry()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Agente, "  Reinicié el switch  ", false);

        await _comentarios.Received(1).CreateAsync(Arg.Is<ComentarioTicket>(c =>
            c.TicketId == 1 && c.UsuarioId == Agente && c.Texto == "Reinicié el switch" && !c.EsInterno));
        Assert.Contains(ticket.Historial, h => h.Accion == TipoAccionTicket.Comentario && h.UsuarioId == Agente);
    }

    [Fact]
    public async Task PublicAnswerFromSupport_IsTheFirstResponse_AndNotifiesTheRequester()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Agente, "Voy en camino", false);

        Assert.NotNull(ticket.FechaPrimeraRespuesta);
        await _notificaciones.Received(1).EnviarNotificacionComentarioAsync(1, Solicitante);
    }

    [Fact]
    public async Task InternalNote_DoesNotStopTheResponseClock_NorReachTheRequester()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Otro, "Revisar con el proveedor", true);

        Assert.Null(ticket.FechaPrimeraRespuesta);
        await _notificaciones.DidNotReceive().EnviarNotificacionComentarioAsync(1, Solicitante);
        await _notificaciones.Received(1).EnviarNotificacionComentarioAsync(1, Agente); // the assignee does get it
    }

    [Fact]
    public async Task CommentFromTheRequester_NotifiesTheAssignee_AndKeepsTheResponseClockRunning()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Solicitante, "Sigue igual", false);

        Assert.Null(ticket.FechaPrimeraRespuesta);
        await _notificaciones.Received(1).EnviarNotificacionComentarioAsync(1, Agente);
    }

    [Fact]
    public async Task NobodyIsNotifiedAboutTheirOwnComment()
    {
        UnTicket();

        await _sut.AgregarAsync(1, Agente, "Nota para mí", true);

        await _notificaciones.DidNotReceiveWithAnyArgs().EnviarNotificacionComentarioAsync(default, default);
    }

    [Fact]
    public async Task UnassignedTicket_CommentFromTheRequester_NotifiesNoOne()
    {
        var ticket = UnTicket();
        ticket.UsuarioAsignadoId = null;

        await _sut.AgregarAsync(1, Solicitante, "¿Alguien lo ve?", false);

        await _notificaciones.DidNotReceiveWithAnyArgs().EnviarNotificacionComentarioAsync(default, default);
    }
}
