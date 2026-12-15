using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using System.Net;

namespace IncidentTracker.Application.Services;

/// <summary>
/// Stores in-app notifications (shown on the Notificaciones page), pings the user's open sessions and
/// queues an e-mail copy when the user wants it (<see cref="Usuario.NotificarPorCorreo"/>).
/// A notification failure is logged and never undoes the ticket operation that triggered it.
/// </summary>
public class NotificationService : INotificationService
{
    private readonly INotificacionRepository _notificaciones;
    private readonly ITicketRepository _tickets;
    private readonly IUsuarioRepository _usuarios;
    private readonly IRolRepository _roles;
    private readonly ILogger<NotificationService> _logger;
    private readonly IRealtimeNotifier? _tiempoReal;
    private readonly ICorreoService? _correo;

    public NotificationService(
        INotificacionRepository notificaciones,
        ITicketRepository tickets,
        IUsuarioRepository usuarios,
        IRolRepository roles,
        ILogger<NotificationService> logger,
        IRealtimeNotifier? tiempoReal = null,
        ICorreoService? correo = null)
    {
        _tiempoReal = tiempoReal;
        _correo = correo;
        _notificaciones = notificaciones;
        _tickets = tickets;
        _usuarios = usuarios;
        _roles = roles;
        _logger = logger;
    }

    public Task EnviarNotificacionTicketAsignadoAsync(int ticketId, int usuarioId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;
            await CrearAsync(usuarioId, ticketId, $"Se te asignó el ticket #{ticketId}: {ticket.Titulo}");
        });

    public Task EnviarNotificacionTicketEscaladoAsync(int ticketId, int usuarioId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;
            await CrearAsync(usuarioId, ticketId,
                $"El ticket #{ticketId} fue escalado al nivel {ticket.NivelActual} y quedó a tu cargo: {ticket.Titulo}");
        });

    public Task EnviarNotificacionTicketResueltoAsync(int ticketId, int usuarioId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;
            await CrearAsync(usuarioId, ticketId, $"Tu ticket #{ticketId} fue resuelto: {ticket.Titulo}");
        });

    public Task EnviarNotificacionSLAVencidoAsync(int ticketId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;

            var destinatarios = await GetSupervisoresAsync();
            if (ticket.UsuarioAsignadoId is int asignado)
                destinatarios.Add(asignado);

            await CrearParaTodosAsync(destinatarios, ticketId, $"Venció el SLA del ticket #{ticketId}: {ticket.Titulo}");
        });

    public Task EnviarNotificacionComentarioAsync(int ticketId, int usuarioId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;

            // Comment notices can be switched off per user.
            var destino = await _usuarios.GetByIdAsync(usuarioId);
            if (destino is { NotificarComentarios: false }) return;

            await CrearAsync(usuarioId, ticketId, $"Nuevo comentario en el ticket #{ticketId}: {ticket.Titulo}");
        });

    public Task EnviarNotificacionRespuestaVencidaAsync(int ticketId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;

            var destinatarios = await GetSupervisoresAsync();
            if (ticket.UsuarioAsignadoId is int asignado)
                destinatarios.Add(asignado);

            await CrearParaTodosAsync(destinatarios, ticketId,
                $"El ticket #{ticketId} sigue sin primera respuesta y ya pasó su plazo: {ticket.Titulo}");
        });

    public Task EnviarNotificacionProblemaRecurrenteAsync(int ticketId) =>
        SafeAsync(async () =>
        {
            var ticket = await _tickets.GetByIdAsync(ticketId);
            if (ticket is null) return;

            await CrearParaTodosAsync(await GetSupervisoresAsync(), ticketId,
                $"El ticket #{ticketId} forma parte de un problema recurrente: {ticket.Titulo}");
        });

    public Task NotificarEnTiempoRealAsync(int usuarioId, string mensaje) =>
        SafeAsync(() => CrearAsync(usuarioId, null, mensaje));

    // ---------- helpers ----------

    private async Task CrearAsync(int usuarioId, int? ticketId, string mensaje)
    {
        await _notificaciones.CreateAsync(new Notificacion
        {
            UsuarioId = usuarioId,
            TicketId = ticketId,
            Mensaje = mensaje.Length > 500 ? mensaje[..497] + "..." : mensaje
        });

        // Stored: now tell the user's open sessions. A failure here never loses the notification.
        if (_tiempoReal is not null)
        {
            try
            {
                await _tiempoReal.NuevaNotificacionAsync(usuarioId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo avisar en tiempo real al usuario {UsuarioId}", usuarioId);
            }
        }

        await EnviarCorreoAsync(usuarioId, ticketId, mensaje);
    }

    /// <summary>A copy of the notification to the user's mailbox (queued, so it never slows the operation down).</summary>
    private async Task EnviarCorreoAsync(int usuarioId, int? ticketId, string mensaje)
    {
        if (_correo is not { EnviarNotificaciones: true })
            return;

        try
        {
            var usuario = await _usuarios.GetByIdAsync(usuarioId);
            if (usuario is not { EsActivo: true, NotificarPorCorreo: true } || string.IsNullOrWhiteSpace(usuario.Email))
                return;

            var enlace = ticketId is int id && !string.IsNullOrEmpty(_correo.UrlBase)
                ? $"<p><a href=\"{WebUtility.HtmlEncode(_correo.UrlBase)}/tickets/{id}\">Abrir el ticket #{id}</a></p>"
                : string.Empty;
            var cuerpo = $"<p>{WebUtility.HtmlEncode(mensaje)}</p>{enlace}" +
                         "<hr /><p style=\"color:#666;font-size:12px\">Mensaje automático de Incident Tracker.</p>";

            await _correo.EncolarAsync(usuario.Email, $"[Incident Tracker] {mensaje}", cuerpo);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo encolar el correo de la notificación para el usuario {UsuarioId}", usuarioId);
        }
    }

    private async Task CrearParaTodosAsync(IEnumerable<int> usuarioIds, int ticketId, string mensaje)
    {
        foreach (var usuarioId in usuarioIds.Distinct())
            await CrearAsync(usuarioId, ticketId, mensaje);
    }

    /// <summary>Active users holding a SPOC or Administrador role: the people who triage problems.</summary>
    private async Task<HashSet<int>> GetSupervisoresAsync()
    {
        var ids = new HashSet<int>();
        foreach (var tipo in new[] { TipoRol.SPOC, TipoRol.Administrador })
        {
            foreach (var rol in await _roles.GetByTipoAsync(tipo))
                foreach (var usuario in await _usuarios.GetByRolAsync(rol.Id))
                    if (usuario.EsActivo)
                        ids.Add(usuario.Id);
        }
        return ids;
    }

    private async Task SafeAsync(Func<Task> accion)
    {
        try
        {
            await accion();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar una notificación");
        }
    }
}
