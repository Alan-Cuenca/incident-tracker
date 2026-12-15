using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace IncidentTracker.Application.Tests;

public class NotificationServiceTests
{
    private readonly INotificacionRepository _notificaciones = Substitute.For<INotificacionRepository>();
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly IUsuarioRepository _usuarios = Substitute.For<IUsuarioRepository>();
    private readonly IRolRepository _roles = Substitute.For<IRolRepository>();
    private readonly NotificationService _sut;

    public NotificationServiceTests()
    {
        _sut = new NotificationService(_notificaciones, _tickets, _usuarios, _roles, NullLogger<NotificationService>.Instance);
        _tickets.GetByIdAsync(1).Returns(new Ticket { Id = 1, Titulo = "Sin red", UsuarioAsignadoId = 7 });
    }

    private void HayUnSupervisor(TipoRol tipo, int rolId, int usuarioId, bool activo = true)
    {
        _roles.GetByTipoAsync(tipo).Returns(new[] { new Rol { Id = rolId, Tipo = tipo } });
        _usuarios.GetByRolAsync(rolId).Returns(new[] { new Usuario { Id = usuarioId, EsActivo = activo } });
    }

    [Fact]
    public async Task Asignado_NotifiesTheAssignee_WithTheTicketTitle()
    {
        await _sut.EnviarNotificacionTicketAsignadoAsync(1, 7);

        await _notificaciones.Received(1).CreateAsync(Arg.Is<Notificacion>(n =>
            n.UsuarioId == 7 && n.TicketId == 1 && n.Mensaje.Contains("Sin red")));
    }

    [Fact]
    public async Task Resuelto_NotifiesTheRequester()
    {
        await _sut.EnviarNotificacionTicketResueltoAsync(1, 10);

        await _notificaciones.Received(1).CreateAsync(Arg.Is<Notificacion>(n => n.UsuarioId == 10 && n.Mensaje.Contains("resuelto")));
    }

    [Fact]
    public async Task SlaVencido_NotifiesTheAssigneeAndEverySupervisorOnce()
    {
        HayUnSupervisor(TipoRol.SPOC, 1, 20);
        HayUnSupervisor(TipoRol.Administrador, 2, 7); // also the assignee: must not be notified twice

        await _sut.EnviarNotificacionSLAVencidoAsync(1);

        var destinatarios = _notificaciones.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(INotificacionRepository.CreateAsync))
            .Select(c => ((Notificacion)c.GetArguments()[0]!).UsuarioId)
            .Order().ToList();
        Assert.Equal(new[] { 7, 20 }, destinatarios);
    }

    [Fact]
    public async Task Recurrente_SkipsInactiveSupervisors()
    {
        HayUnSupervisor(TipoRol.SPOC, 1, 20, activo: false);

        await _sut.EnviarNotificacionProblemaRecurrenteAsync(1);

        await _notificaciones.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task UnknownTicket_IsIgnored()
    {
        await _sut.EnviarNotificacionTicketAsignadoAsync(999, 7);

        await _notificaciones.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task AFailingRepository_NeverBreaksTheCaller()
    {
        _notificaciones.CreateAsync(Arg.Any<Notificacion>()).ThrowsAsync(new InvalidOperationException("db caída"));

        var ex = await Record.ExceptionAsync(() => _sut.EnviarNotificacionTicketAsignadoAsync(1, 7));

        Assert.Null(ex);
    }

    [Fact]
    public async Task LongMessages_AreTruncatedToTheColumnSize()
    {
        await _sut.NotificarEnTiempoRealAsync(7, new string('x', 900));

        await _notificaciones.Received(1).CreateAsync(Arg.Is<Notificacion>(n => n.Mensaje.Length == 500 && n.TicketId == null));
    }

    // ---------- Tiempo real ----------

    [Fact]
    public async Task StoredNotification_IsAnnouncedToTheRecipientInRealTime_AfterItIsSaved()
    {
        var tiempoReal = Substitute.For<IRealtimeNotifier>();
        var sut = new NotificationService(_notificaciones, _tickets, _usuarios, _roles, NullLogger<NotificationService>.Instance, tiempoReal);

        await sut.EnviarNotificacionTicketAsignadoAsync(1, 7);

        Received.InOrder(() =>
        {
            _notificaciones.CreateAsync(Arg.Any<Notificacion>());
            tiempoReal.NuevaNotificacionAsync(7);
        });
    }

    [Fact]
    public async Task RealTimeFailure_DoesNotLoseTheNotification_NorStopTheOthers()
    {
        HayUnSupervisor(TipoRol.SPOC, 1, 3);
        _tickets.GetByIdAsync(1).Returns(new Ticket { Id = 1, Titulo = "Sin red", UsuarioAsignadoId = 7 });
        var tiempoReal = Substitute.For<IRealtimeNotifier>();
        tiempoReal.NuevaNotificacionAsync(Arg.Any<int>()).ThrowsAsync(new InvalidOperationException("circuito cerrado"));
        var sut = new NotificationService(_notificaciones, _tickets, _usuarios, _roles, NullLogger<NotificationService>.Instance, tiempoReal);

        var ex = await Record.ExceptionAsync(() => sut.EnviarNotificacionSLAVencidoAsync(1));

        Assert.Null(ex);
        await _notificaciones.Received(2).CreateAsync(Arg.Any<Notificacion>()); // supervisor and assignee
    }

    [Fact]
    public async Task WithoutARealTimeChannel_NotificationsStillWork()
    {
        var ex = await Record.ExceptionAsync(() => _sut.EnviarNotificacionTicketAsignadoAsync(1, 7));

        Assert.Null(ex);
        await _notificaciones.Received(1).CreateAsync(Arg.Any<Notificacion>());
    }

    // ---------- Correo ----------

    private NotificationService ConCorreo(ICorreoService correo) =>
        new(_notificaciones, _tickets, _usuarios, _roles, NullLogger<NotificationService>.Instance, null, correo);

    private static ICorreoService UnCorreo(bool notificaciones = true, string urlBase = "https://soporte.test")
    {
        var correo = Substitute.For<ICorreoService>();
        correo.Habilitado.Returns(true);
        correo.EnviarNotificaciones.Returns(notificaciones);
        correo.UrlBase.Returns(urlBase);
        return correo;
    }

    [Fact]
    public async Task Email_EachNotificationIsAlsoQueuedForTheRecipientsMailbox_WithALinkToTheTicket()
    {
        var correo = UnCorreo();
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = true });

        await ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7);

        await correo.Received(1).EncolarAsync("tomas@test.local",
            Arg.Is<string>(a => a.Contains("Sin red")),
            Arg.Is<string>(c => c.Contains("https://soporte.test/tickets/1")));
    }

    [Fact]
    public async Task Email_TextTypedByUsersIsHtmlEncoded()
    {
        var correo = UnCorreo();
        _tickets.GetByIdAsync(1).Returns(new Ticket { Id = 1, Titulo = "<script>alert(1)</script>", UsuarioAsignadoId = 7 });
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = true });

        await ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7);

        await correo.Received(1).EncolarAsync(Arg.Any<string>(), Arg.Any<string>(),
            Arg.Is<string>(c => !c.Contains("<script>") && c.Contains("&lt;script&gt;")));
    }

    [Fact]
    public async Task Email_WithoutABaseUrl_TheMessageGoesOutWithoutALink()
    {
        var correo = UnCorreo(urlBase: "");
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = true });

        await ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7);

        await correo.Received(1).EncolarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Is<string>(c => !c.Contains("<a ")));
    }

    [Fact]
    public async Task Email_IsSkippedWhenNotificationMailIsOff_OrTheUserCannotReceiveIt()
    {
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = true });
        var apagado = UnCorreo(notificaciones: false);
        await ConCorreo(apagado).EnviarNotificacionTicketAsignadoAsync(1, 7);
        await apagado.DidNotReceiveWithAnyArgs().EncolarAsync(default!, default!, default!);

        var correo = UnCorreo();
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = false });
        await ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7);
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "", EsActivo = true });
        await ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7);
        await correo.DidNotReceiveWithAnyArgs().EncolarAsync(default!, default!, default!);
    }

    [Fact]
    public async Task Preferences_AUserWhoTurnedMailOffStillGetsTheInAppNotification_ButNoEmail()
    {
        var correo = UnCorreo();
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = true, NotificarPorCorreo = false });

        await ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7);

        await _notificaciones.Received(1).CreateAsync(Arg.Is<Notificacion>(n => n.UsuarioId == 7));
        await correo.DidNotReceiveWithAnyArgs().EncolarAsync(default!, default!, default!);
    }

    [Fact]
    public async Task Preferences_ACommentNoticeIsDropped_WhenTheUserSwitchedThemOff()
    {
        _usuarios.GetByIdAsync(10).Returns(new Usuario { Id = 10, EsActivo = true, NotificarComentarios = false });

        await _sut.EnviarNotificacionComentarioAsync(1, 10);

        await _notificaciones.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Preferences_OtherNoticesStillArriveWithoutCommentNotices()
    {
        _usuarios.GetByIdAsync(10).Returns(new Usuario { Id = 10, EsActivo = true, NotificarComentarios = false });

        await _sut.EnviarNotificacionTicketResueltoAsync(1, 10);

        await _notificaciones.Received(1).CreateAsync(Arg.Is<Notificacion>(n => n.UsuarioId == 10));
    }

    [Fact]
    public async Task Email_FailureDoesNotLoseTheStoredNotification()
    {
        var correo = UnCorreo();
        _usuarios.GetByIdAsync(7).Returns(new Usuario { Id = 7, Email = "tomas@test.local", EsActivo = true });
        correo.EncolarAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("cola cerrada")));

        var ex = await Record.ExceptionAsync(() => ConCorreo(correo).EnviarNotificacionTicketAsignadoAsync(1, 7));

        Assert.Null(ex);
        await _notificaciones.Received(1).CreateAsync(Arg.Any<Notificacion>());
    }
}
