using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

/// <summary>
/// The comment thread of a ticket. Who may read or write is decided by <see cref="TicketWorkflow"/>;
/// this service stores the comment and its consequences: the history entry, the "first response" clock
/// (a public answer from support stops it) and the notification to the other party.
/// </summary>
public class ComentarioService : IComentarioService
{
    public const int MaxLength = 2000;

    private readonly IComentarioRepository _comentarios;
    private readonly ITicketRepository _tickets;
    private readonly INotificationService _notificaciones;
    private readonly IUnitOfWork _uow;

    public ComentarioService(
        IComentarioRepository comentarios,
        ITicketRepository tickets,
        INotificationService notificaciones,
        IUnitOfWork uow)
    {
        _comentarios = comentarios;
        _tickets = tickets;
        _notificaciones = notificaciones;
        _uow = uow;
    }

    public async Task<IEnumerable<ComentarioDto>> ListarAsync(int ticketId, bool incluirInternos) =>
        (await _comentarios.GetByTicketAsync(ticketId, incluirInternos)).Select(ToDto).ToList();

    public Task<ComentarioDto> AgregarAsync(int ticketId, int usuarioId, string texto, bool esInterno) => _uow.ExecuteAsync(async () =>
    {
        texto = (texto ?? string.Empty).Trim();
        if (texto.Length == 0)
            throw new TicketValidationException("Escribe el comentario");
        if (texto.Length > MaxLength)
            throw new TicketValidationException($"El comentario no puede superar {MaxLength} caracteres");

        var ticket = await _tickets.GetByIdAsync(ticketId)
            ?? throw new TicketValidationException("Ticket no encontrado");
        if (ticket.Estado is EstadoTicket.Cerrado or EstadoTicket.Cancelado)
            throw new TicketValidationException($"El ticket {ticketId} está {ticket.Estado} y no admite comentarios");

        var comentario = await _comentarios.CreateAsync(new ComentarioTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Texto = texto,
            EsInterno = esInterno
        });

        var esSoporte = usuarioId != ticket.UsuarioCreadorId;
        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Comentario,
            Descripcion = esInterno ? "Nota interna agregada" : "Comentario agregado"
        });

        // A public answer from someone other than the requester is the first response.
        if (!esInterno && esSoporte && ticket.FechaPrimeraRespuesta is null)
            ticket.FechaPrimeraRespuesta = DateTime.UtcNow;
        await _tickets.UpdateAsync(ticket);

        // Tell the other side of the conversation (internal notes never reach the requester).
        var destinatario = esSoporte ? (esInterno ? ticket.UsuarioAsignadoId : ticket.UsuarioCreadorId) : ticket.UsuarioAsignadoId;
        if (destinatario is int destino && destino != usuarioId)
            await _uow.AfterCommitAsync(() => _notificaciones.EnviarNotificacionComentarioAsync(ticketId, destino));

        return ToDto(comentario);
    });

    private static ComentarioDto ToDto(ComentarioTicket c) => new()
    {
        Id = c.Id,
        TicketId = c.TicketId,
        UsuarioId = c.UsuarioId,
        UsuarioNombre = $"{c.Usuario?.Nombres} {c.Usuario?.Apellidos}".Trim(),
        Texto = c.Texto,
        EsInterno = c.EsInterno,
        FechaCreacion = c.FechaCreacion
    };
}
