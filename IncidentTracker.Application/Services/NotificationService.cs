using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace IncidentTracker.Application.Services;

/// <summary>
/// Stores in-app notifications (shown on the Notificaciones page). There is no e-mail or push channel yet;
/// <see cref="NotificarEnTiempoRealAsync"/> only persists the message, so a SignalR/e-mail sender can be
/// added behind the same interface without touching <see cref="TicketService"/>.
/// A notification failure is logged and never undoes the ticket operation that triggered it.
/// </summary>
public class NotificationService : INotificationService
{
    private readonly INotificacionRepository _notificaciones;
    private readonly ITicketRepository _tickets;
    private readonly IUsuarioRepository _usuarios;
    private readonly IRolRepository _roles;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        INotificacionRepository notificaciones,
        ITicketRepository tickets,
        IUsuarioRepository usuarios,
        IRolRepository roles,
        ILogger<NotificationService> logger)
    {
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

    private Task CrearAsync(int usuarioId, int? ticketId, string mensaje) =>
        _notificaciones.CreateAsync(new Notificacion
        {
            UsuarioId = usuarioId,
            TicketId = ticketId,
            Mensaje = mensaje.Length > 500 ? mensaje[..497] + "..." : mensaje
        });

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
