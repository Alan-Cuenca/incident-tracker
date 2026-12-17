using IncidentTracker.Application.DTOs;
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
    private readonly IAdjuntoRepository _adjuntos = Substitute.For<IAdjuntoRepository>();
    private readonly ComentarioService _sut;

    private const int Solicitante = 10, Agente = 7, Otro = 8;

    public ComentarioServiceTests()
    {
        _comentarios.CreateAsync(Arg.Any<ComentarioTicket>()).Returns(c => c.Arg<ComentarioTicket>());
        _tickets.UpdateAsync(Arg.Any<Ticket>()).Returns(c => c.Arg<Ticket>());
        _comentarios.CreateAsync(Arg.Any<ComentarioTicket>()).Returns(c => { var n = c.Arg<ComentarioTicket>(); n.Id = 30; return n; });
        _adjuntos.CreateAsync(Arg.Any<AdjuntoTicket>()).Returns(c => c.Arg<AdjuntoTicket>());
        _sut = new ComentarioService(_comentarios, _tickets, _notificaciones, new InProcessUnitOfWork(), _adjuntos);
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

    // ---------- Files sent with the comment ----------

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private static ArchivoNuevoDto Archivo(string nombre = "captura.png", byte[]? contenido = null) => new(nombre, contenido ?? Png);

    private ComentarioService ConAnalizador(IAnalizadorDeArchivos analizador) =>
        new(_comentarios, _tickets, _notificaciones, new InProcessUnitOfWork(), _adjuntos, analizador);

    [Fact]
    public async Task Files_AreStoredWithTheComment_AndTheHistorySaysSo()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Solicitante, "Adjunto la captura", false, [Archivo(), Archivo("log.txt", [65, 66])]);

        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a =>
            a.TicketId == 1 && a.ComentarioId == 30 && a.SubidoPorId == Solicitante && a.NombreArchivo == "captura.png" &&
            a.TipoContenido == "image/png" && a.Tamano == Png.Length));
        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo == "log.txt" && a.ComentarioId == 30));
        Assert.Contains(ticket.Historial, h => h.Descripcion == "Comentario agregado con 2 archivo(s)");
    }

    [Fact]
    public async Task Files_OfAnInternalNoteAreStoredWithIt()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Agente, "Log del servidor", true, [Archivo("log.txt", [65])]);

        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.ComentarioId == 30));
        Assert.Contains(ticket.Historial, h => h.Descripcion == "Nota interna agregada con 1 archivo(s)");
    }

    [Fact]
    public async Task Files_ACommentWithoutFilesKeepsItsUsualHistoryEntry()
    {
        var ticket = UnTicket();

        await _sut.AgregarAsync(1, Solicitante, "Hola", false, []);

        await _adjuntos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
        Assert.Contains(ticket.Historial, h => h.Descripcion == "Comentario agregado");
    }

    [Theory]
    [InlineData("virus.exe")]   // type not allowed
    [InlineData("falso.png")]   // content is not a PNG
    public async Task Files_OneRefusedFileLeavesNoCommentBehind(string nombre)
    {
        UnTicket();

        await Assert.ThrowsAsync<DomainException>(() =>
            _sut.AgregarAsync(1, Solicitante, "Mira", false, [Archivo(), Archivo(nombre, [65, 66, 67])]));

        await _comentarios.DidNotReceiveWithAnyArgs().CreateAsync(default!);
        await _adjuntos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Files_ACommentTakesAtMostFiveAndATicketAtMostTen()
    {
        UnTicket();
        var seis = Enumerable.Range(0, AdjuntoService.MaxPorComentario + 1).Select(i => Archivo($"f{i}.png")).ToList();
        await Assert.ThrowsAsync<DomainException>(() => _sut.AgregarAsync(1, Solicitante, "Muchos", false, seis));

        _adjuntos.ContarPorTicketAsync(1).Returns(AdjuntoService.MaxPorTicket - 1);
        await Assert.ThrowsAsync<DomainException>(() => _sut.AgregarAsync(1, Solicitante, "Uno de más", false, [Archivo(), Archivo("b.png")]));
        await _sut.AgregarAsync(1, Solicitante, "Justo", false, [Archivo()]);

        await _adjuntos.Received(1).CreateAsync(Arg.Any<AdjuntoTicket>());
    }

    [Fact]
    public async Task Files_AnInfectedOneIsRefused_AndSoIsTheWholeComment()
    {
        UnTicket();
        var analizador = Substitute.For<IAnalizadorDeArchivos>();
        analizador.AnalizarAsync("malo.txt", Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(new ResultadoAnalisis("Eicar-Test-Signature"));
        analizador.AnalizarAsync("bueno.txt", Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(ResultadoAnalisis.Limpio);

        await Assert.ThrowsAsync<DomainException>(() =>
            ConAnalizador(analizador).AgregarAsync(1, Solicitante, "Dos", false, [Archivo("bueno.txt", [65]), Archivo("malo.txt", [66])]));

        await _comentarios.DidNotReceiveWithAnyArgs().CreateAsync(default!);
        await _adjuntos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Files_AClosedTicketTakesNeitherComment_NorFiles()
    {
        UnTicket(EstadoTicket.Cerrado);

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.AgregarAsync(1, Solicitante, "Tarde", false, [Archivo()]));

        await _adjuntos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    // ---------- External file store ----------

    [Fact]
    public async Task Store_FilesOfACommentGoToTheStore()
    {
        UnTicket();
        var almacen = new AlmacenEnMemoria();
        var servicio = new ComentarioService(_comentarios, _tickets, _notificaciones, new InProcessUnitOfWork(), _adjuntos, null, almacen);

        await servicio.AgregarAsync(1, Solicitante, "Mira", false, [Archivo(), Archivo("log.txt", [65, 66])]);

        Assert.Equal(2, almacen.Archivos.Count);
        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo == "captura.png" && a.ClaveAlmacen != null && a.Contenido.Length == 0));
        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo == "log.txt" && a.ClaveAlmacen != null && a.Contenido.Length == 0));
    }

    [Fact]
    public async Task Store_IfTheCommentCannotBeSaved_NoFileIsLeftInTheStore()
    {
        UnTicket();
        var almacen = new AlmacenEnMemoria();
        var servicio = new ComentarioService(_comentarios, _tickets, _notificaciones, new InProcessUnitOfWork(), _adjuntos, null, almacen);
        // The second file's row fails after the first one is already in the store.
        _adjuntos.CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo == "log.txt")).Returns<AdjuntoTicket>(_ => throw new InvalidOperationException("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            servicio.AgregarAsync(1, Solicitante, "Mira", false, [Archivo(), Archivo("log.txt", [65, 66])]));

        Assert.Empty(almacen.Archivos);
    }
}
