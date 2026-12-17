using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Security;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;

namespace IncidentTracker.Application.Services;

public enum VistaTickets
{
    /// <summary>Tickets the user opened.</summary>
    Creados,
    /// <summary>Tickets assigned to the user.</summary>
    Asignados,
    /// <summary>Open tickets nobody has taken yet.</summary>
    SinAsignar,
    /// <summary>Every ticket (support staff only).</summary>
    Todos
}

/// <summary>
/// The ticket operations as seen by a signed-in user: every call checks <see cref="TicketPermissions"/>
/// before delegating to <see cref="ITicketService"/>, so the rules hold wherever the UI calls from.
/// </summary>
public class TicketWorkflow
{
    private readonly ITicketService _tickets;
    private readonly IComentarioService _comentarios;

    public TicketWorkflow(ITicketService tickets, IComentarioService comentarios)
    {
        _tickets = tickets;
        _comentarios = comentarios;
    }

    /// <summary>Null when the ticket does not exist or the user may not see it (the same answer, on purpose).</summary>
    public async Task<TicketDto?> GetAsync(UsuarioDto actor, int ticketId)
    {
        var ticket = await _tickets.GetByIdAsync(ticketId);
        return ticket is not null && TicketPermissions.PuedeVer(actor, ticket) ? ticket : null;
    }

    public async Task<IEnumerable<TicketDto>> ListarAsync(UsuarioDto actor, VistaTickets vista)
    {
        switch (vista)
        {
            case VistaTickets.Creados:
                return await _tickets.GetByUsuarioAsync(actor.Id);
            case VistaTickets.Asignados when actor.VeTodosLosTickets:
                return await _tickets.GetAsignadosAsync(actor.Id);
            case VistaTickets.SinAsignar when actor.VeTodosLosTickets:
                return await _tickets.GetSinAsignarAsync();
            case VistaTickets.Todos when actor.VeTodosLosTickets:
                return await _tickets.GetAllAsync();
            default:
                throw new AccesoDenegadoException();
        }
    }

    public Task<TicketDto> CrearAsync(UsuarioDto actor, CreateTicketDto dto) => _tickets.CreateAsync(dto, actor.Id);

    public async Task<TicketDto> AsignarAsync(UsuarioDto actor, int ticketId, int usuarioAsignadoId)
    {
        await RequireAsync(actor, ticketId, TicketPermissions.PuedeAsignar);
        return await _tickets.AsignarAsync(ticketId, usuarioAsignadoId, actor.Id);
    }

    public async Task<TicketDto> AsignarAutomaticoAsync(UsuarioDto actor, int ticketId)
    {
        await RequireAsync(actor, ticketId, TicketPermissions.PuedeAsignar);
        return await _tickets.AsignarAutomaticoAsync(ticketId);
    }

    public async Task<TicketDto> EscalarAsync(UsuarioDto actor, int ticketId, string motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
            throw new TicketValidationException("Indica el motivo del escalamiento");

        await RequireAsync(actor, ticketId, TicketPermissions.PuedeEscalar);
        return await _tickets.EscalarAsync(ticketId, actor.Id, motivo.Trim());
    }

    public async Task<TicketDto> ResolverAsync(UsuarioDto actor, int ticketId, string solucion)
    {
        if (string.IsNullOrWhiteSpace(solucion))
            throw new TicketValidationException("Describe la solución aplicada");

        await RequireAsync(actor, ticketId, TicketPermissions.PuedeResolver);
        return await _tickets.ResolverAsync(ticketId, solucion.Trim(), actor.Id);
    }

    public async Task<TicketDto> CerrarAsync(UsuarioDto actor, int ticketId)
    {
        await RequireAsync(actor, ticketId, TicketPermissions.PuedeCerrar);
        return await _tickets.CerrarAsync(ticketId, actor.Id);
    }

    public async Task<TicketDto> ReabrirAsync(UsuarioDto actor, int ticketId)
    {
        await RequireAsync(actor, ticketId, TicketPermissions.PuedeReabrir);
        return await _tickets.CambiarEstadoAsync(ticketId, EstadoTicket.EnProgreso, actor.Id);
    }

    public async Task<TicketDto> CancelarAsync(UsuarioDto actor, int ticketId)
    {
        await RequireAsync(actor, ticketId, TicketPermissions.PuedeCancelar);
        return await _tickets.CambiarEstadoAsync(ticketId, EstadoTicket.Cancelado, actor.Id);
    }

    /// <summary>Moves a ticket between the working states only; resolving, closing and cancelling have their own operations.</summary>
    public async Task<TicketDto> CambiarEstadoAsync(UsuarioDto actor, int ticketId, EstadoTicket nuevoEstado)
    {
        if (!TicketPermissions.EstadosManuales.Contains(nuevoEstado))
            throw new TicketValidationException($"No se puede cambiar el estado a {nuevoEstado} desde aquí");

        await RequireAsync(actor, ticketId, TicketPermissions.PuedeCambiarEstado);
        return await _tickets.CambiarEstadoAsync(ticketId, nuevoEstado, actor.Id);
    }

    /// <summary>The comment thread, without internal notes unless the user is support staff.</summary>
    public async Task<IEnumerable<ComentarioDto>> ComentariosAsync(UsuarioDto actor, int ticketId)
    {
        var ticket = await GetAsync(actor, ticketId) ?? throw new TicketValidationException("Ticket no encontrado");
        return await _comentarios.ListarAsync(ticket.Id, TicketPermissions.PuedeVerNotasInternas(actor));
    }

    public async Task<ComentarioDto> ComentarAsync(UsuarioDto actor, int ticketId, string texto, bool esInterno = false, IReadOnlyList<ArchivoNuevoDto>? archivos = null)
    {
        await RequireAsync(actor, ticketId, TicketPermissions.PuedeComentar);
        if (esInterno && !TicketPermissions.PuedeVerNotasInternas(actor))
            throw new AccesoDenegadoException();

        return await _comentarios.AgregarAsync(ticketId, actor.Id, texto, esInterno, archivos);
    }

    private async Task RequireAsync(UsuarioDto actor, int ticketId, Func<UsuarioDto, TicketDto, bool> permiso)
    {
        var ticket = await _tickets.GetByIdAsync(ticketId)
            ?? throw new TicketValidationException("Ticket no encontrado");

        // A ticket the user cannot even see looks the same as one that does not exist.
        if (!TicketPermissions.PuedeVer(actor, ticket))
            throw new TicketValidationException("Ticket no encontrado");

        if (!permiso(actor, ticket))
            throw new AccesoDenegadoException();
    }
}
