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
    private readonly IAdjuntoRepository? _adjuntos;
    private readonly IAnalizadorDeArchivos? _analizador;
    private readonly IAlmacenDeArchivos? _almacen;

    public ComentarioService(
        IComentarioRepository comentarios,
        ITicketRepository tickets,
        INotificationService notificaciones,
        IUnitOfWork uow,
        IAdjuntoRepository? adjuntos = null,
        IAnalizadorDeArchivos? analizador = null,
        IAlmacenDeArchivos? almacen = null)
    {
        _comentarios = comentarios;
        _tickets = tickets;
        _notificaciones = notificaciones;
        _uow = uow;
        _adjuntos = adjuntos;
        _analizador = analizador;
        _almacen = almacen;
    }

    public async Task<IEnumerable<ComentarioDto>> ListarAsync(int ticketId, bool incluirInternos) =>
        (await _comentarios.GetByTicketAsync(ticketId, incluirInternos)).Select(ToDto).ToList();

    public async Task<ComentarioDto> AgregarAsync(int ticketId, int usuarioId, string texto, bool esInterno, IReadOnlyList<ArchivoNuevoDto>? archivos = null)
    {
        // Files written to the store before the transaction ends are removed if it does not.
        var escritos = new List<string>();
        try
        {
            return await _uow.ExecuteAsync(() => AgregarEnTransaccionAsync(ticketId, usuarioId, texto, esInterno, archivos, escritos));
        }
        catch
        {
            await AdjuntosEnAlmacen.DeshacerAsync(_almacen, escritos);
            throw;
        }
    }

    private async Task<ComentarioDto> AgregarEnTransaccionAsync(int ticketId, int usuarioId, string texto, bool esInterno,
        IReadOnlyList<ArchivoNuevoDto>? archivos, List<string> escritos)
    {
        await AdjuntosEnAlmacen.DeshacerAsync(_almacen, escritos); // a retried attempt starts clean
        texto = (texto ?? string.Empty).Trim();
        if (texto.Length == 0)
            throw new TicketValidationException("Escribe el comentario");
        if (texto.Length > MaxLength)
            throw new TicketValidationException($"El comentario no puede superar {MaxLength} caracteres");

        var ticket = await _tickets.GetByIdAsync(ticketId)
            ?? throw new TicketValidationException("Ticket no encontrado");
        if (ticket.Estado is EstadoTicket.Cerrado or EstadoTicket.Cancelado)
            throw new TicketValidationException($"El ticket {ticketId} está {ticket.Estado} y no admite comentarios");

        // Every file is checked before anything is stored, so a refused one leaves no comment behind.
        var validados = await ValidarArchivosAsync(ticketId, archivos);

        var comentario = await _comentarios.CreateAsync(new ComentarioTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Texto = texto,
            EsInterno = esInterno
        });

        foreach (var (nombre, tipo, bytes) in validados)
        {
            var nuevo = new AdjuntoTicket
            {
                TicketId = ticketId,
                ComentarioId = comentario.Id,
                SubidoPorId = usuarioId,
                NombreArchivo = nombre,
                TipoContenido = tipo,
                Tamano = bytes.Length
            };
            await AdjuntosEnAlmacen.GuardarAsync(_almacen, nuevo, bytes, escritos);
            await _adjuntos!.CreateAsync(nuevo);
        }

        var esSoporte = usuarioId != ticket.UsuarioCreadorId;
        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Comentario,
            Descripcion = (esInterno, validados.Count) switch
            {
                (true, 0) => "Nota interna agregada",
                (false, 0) => "Comentario agregado",
                (true, _) => $"Nota interna agregada con {validados.Count} archivo(s)",
                (false, _) => $"Comentario agregado con {validados.Count} archivo(s)"
            }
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
    }

    private async Task<List<(string Nombre, string Tipo, byte[] Bytes)>> ValidarArchivosAsync(int ticketId, IReadOnlyList<ArchivoNuevoDto>? archivos)
    {
        var validados = new List<(string, string, byte[])>();
        if (archivos is not { Count: > 0 })
            return validados;

        if (_adjuntos is null)
            throw new InvalidOperationException("Attachments are not available in this service.");
        if (archivos.Count > AdjuntoService.MaxPorComentario)
            throw new DomainException($"Un comentario admite hasta {AdjuntoService.MaxPorComentario} archivos");
        if (await _adjuntos.ContarPorTicketAsync(ticketId) + archivos.Count > AdjuntoService.MaxPorTicket)
            throw new DomainException($"Un ticket admite hasta {AdjuntoService.MaxPorTicket} adjuntos");

        foreach (var archivo in archivos)
        {
            var (nombre, extension, tipo) = AdjuntoService.ValidarNombre(archivo.Nombre);
            AdjuntoService.ValidarContenido(extension, archivo.Contenido);
            await AdjuntoService.AnalizarAsync(_analizador, nombre, archivo.Contenido);
            validados.Add((nombre, tipo, archivo.Contenido));
        }
        return validados;
    }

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
