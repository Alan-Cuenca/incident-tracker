using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.Security;

/// <summary>
/// Who may do what with a ticket. Pure functions over the signed-in user and the ticket, used both by
/// <see cref="Services.TicketWorkflow"/> (to enforce) and by the pages (to show or hide buttons).
/// </summary>
public static class TicketPermissions
{
    /// <summary>The states an agent can move an open ticket between by hand.</summary>
    public static readonly EstadoTicket[] EstadosManuales =
        [EstadoTicket.EnProgreso, EstadoTicket.PendienteUsuario, EstadoTicket.PendienteProveedor];

    public static bool EsCreador(UsuarioDto u, TicketDto t) => u.Id == t.UsuarioCreadorId;

    public static bool EsAsignado(UsuarioDto u, TicketDto t) => t.UsuarioAsignadoId == u.Id;

    public static bool PuedeVer(UsuarioDto u, TicketDto t) =>
        u.VeTodosLosTickets || EsCreador(u, t);

    /// <summary>Manual assignment is for roles flagged PuedeAsignarTickets (SPOC, administrators).</summary>
    public static bool PuedeAsignar(UsuarioDto u, TicketDto t) =>
        t.EstaAbierto && u.PuedeAsignarTickets;

    /// <summary>Supervisors escalate any ticket; an agent only the ones assigned to them, and never past the provider.</summary>
    public static bool PuedeEscalar(UsuarioDto u, TicketDto t) =>
        t.EstaAbierto &&
        t.NivelActual != NivelSoporte.Proveedor &&
        u.PuedeEscalarTickets &&
        (u.EsSupervisor || EsAsignado(u, t));

    public static bool PuedeResolver(UsuarioDto u, TicketDto t) =>
        t.EstaAbierto && (u.EsSupervisor || (u.EsSoporte && EsAsignado(u, t)));

    public static bool PuedeCambiarEstado(UsuarioDto u, TicketDto t) => PuedeResolver(u, t);

    /// <summary>The requester confirms a resolved ticket by closing it (a supervisor can too).</summary>
    public static bool PuedeCerrar(UsuarioDto u, TicketDto t) =>
        t.Estado == EstadoTicket.Resuelto && (EsCreador(u, t) || u.EsSupervisor);

    /// <summary>The requester can reopen a resolved ticket that did not really fix the problem.</summary>
    public static bool PuedeReabrir(UsuarioDto u, TicketDto t) => PuedeCerrar(u, t);

    /// <summary>Anyone who can see a ticket can comment on it until it is closed or cancelled.</summary>
    public static bool PuedeComentar(UsuarioDto u, TicketDto t) =>
        PuedeVer(u, t) && t.Estado is not (EstadoTicket.Cerrado or EstadoTicket.Cancelado);

    /// <summary>Internal notes are a support-staff channel; the requester neither reads nor writes them.</summary>
    public static bool PuedeVerNotasInternas(UsuarioDto u) => u.VeTodosLosTickets;

    public static bool PuedeCancelar(UsuarioDto u, TicketDto t) =>
        t.EstaAbierto && (EsCreador(u, t) || u.EsSupervisor);
}
