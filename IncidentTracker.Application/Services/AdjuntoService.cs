using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Mapping;
using IncidentTracker.Application.Security;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class AdjuntoService : IAdjuntoService
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxPorTicket = 10;
    public const int MaxNombre = 150;

    /// <summary>Allowed extensions and the content type they are served with (never what the browser claimed).</summary>
    public static readonly IReadOnlyDictionary<string, string> Tipos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain",
        [".log"] = "text/plain",
        [".csv"] = "text/csv",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".zip"] = "application/zip"
    };

    private readonly IAdjuntoRepository _adjuntos;
    private readonly ITicketRepository _tickets;
    private readonly IUnitOfWork _uow;

    public AdjuntoService(IAdjuntoRepository adjuntos, ITicketRepository tickets, IUnitOfWork uow)
    {
        _adjuntos = adjuntos;
        _tickets = tickets;
        _uow = uow;
    }

    public async Task<IEnumerable<AdjuntoDto>> ListarAsync(UsuarioDto actor, int ticketId)
    {
        var ticket = await GetVisibleAsync(actor, ticketId);
        if (ticket is null)
            return [];
        return (await _adjuntos.GetByTicketAsync(ticketId)).Select(a => ToDto(a)).ToList();
    }

    public Task<AdjuntoDto> SubirAsync(UsuarioDto actor, int ticketId, string nombreArchivo, Stream contenido) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await GetVisibleAsync(actor, ticketId) ?? throw new TicketValidationException("Ticket no encontrado");
        if (!TicketPermissions.PuedeComentar(actor, ticket))
            throw new TicketValidationException($"El ticket {ticketId} está {ticket.Estado} y no admite adjuntos");

        var nombre = LimpiarNombre(nombreArchivo);
        var extension = Path.GetExtension(nombre);
        if (!Tipos.TryGetValue(extension, out var tipo))
            throw new DomainException($"No se admiten archivos «{(extension.Length == 0 ? "sin extensión" : extension)}». Permitidos: {string.Join(", ", Tipos.Keys.Order())}");

        if (await _adjuntos.ContarPorTicketAsync(ticketId) >= MaxPorTicket)
            throw new DomainException($"Un ticket admite hasta {MaxPorTicket} adjuntos");

        var bytes = await LeerAsync(contenido);
        if (bytes.Length == 0)
            throw new DomainException("El archivo está vacío");
        if (!FirmaValida(extension, bytes))
            throw new DomainException($"El contenido no corresponde a un archivo {extension}");

        var adjunto = await _adjuntos.CreateAsync(new AdjuntoTicket
        {
            TicketId = ticketId,
            SubidoPorId = actor.Id,
            NombreArchivo = nombre,
            TipoContenido = tipo,
            Tamano = bytes.Length,
            Contenido = bytes
        });

        await RegistrarAsync(ticketId, actor.Id, $"Adjunto agregado: {nombre}");
        return ToDto(adjunto, actor);
    });

    public async Task<AdjuntoArchivoDto?> DescargarAsync(UsuarioDto actor, int ticketId, int adjuntoId)
    {
        if (await GetVisibleAsync(actor, ticketId) is null)
            return null;

        var adjunto = await _adjuntos.GetByIdAsync(adjuntoId);
        if (adjunto is null || adjunto.TicketId != ticketId)
            return null;

        return new AdjuntoArchivoDto { NombreArchivo = adjunto.NombreArchivo, TipoContenido = adjunto.TipoContenido, Contenido = adjunto.Contenido };
    }

    public Task EliminarAsync(UsuarioDto actor, int ticketId, int adjuntoId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await GetVisibleAsync(actor, ticketId) ?? throw new TicketValidationException("Ticket no encontrado");
        if (ticket.Estado is EstadoTicket.Cerrado or EstadoTicket.Cancelado)
            throw new TicketValidationException($"El ticket {ticketId} está {ticket.Estado} y no admite cambios");

        var adjunto = await _adjuntos.GetByIdAsync(adjuntoId);
        if (adjunto is null || adjunto.TicketId != ticketId)
            throw new DomainException("Adjunto no encontrado");
        if (adjunto.SubidoPorId != actor.Id && !actor.EsSupervisor)
            throw new AccesoDenegadoException();

        await _adjuntos.DeleteAsync(adjuntoId);
        await RegistrarAsync(ticketId, actor.Id, $"Adjunto eliminado: {adjunto.NombreArchivo}");
    });

    /// <summary>A ticket the user cannot see looks the same as one that does not exist.</summary>
    private async Task<TicketDto?> GetVisibleAsync(UsuarioDto actor, int ticketId)
    {
        var ticket = (await _tickets.GetByIdAsync(ticketId))?.ToDto();
        return ticket is not null && TicketPermissions.PuedeVer(actor, ticket) ? ticket : null;
    }

    private async Task RegistrarAsync(int ticketId, int usuarioId, string descripcion)
    {
        var ticket = await _tickets.GetByIdAsync(ticketId);
        if (ticket is null) return;
        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Comentario,
            Descripcion = descripcion
        });
        await _tickets.UpdateAsync(ticket);
    }

    /// <summary>Drops any path the browser sent, control characters and over-long names.</summary>
    internal static string LimpiarNombre(string? nombre)
    {
        var limpio = Path.GetFileName((nombre ?? string.Empty).Replace('\\', '/'));
        limpio = new string(limpio.Where(c => !char.IsControl(c) && c != '"' && c != '<' && c != '>').ToArray()).Trim();
        if (limpio.Length == 0)
            throw new DomainException("El archivo necesita un nombre");
        if (limpio.Length > MaxNombre)
        {
            var ext = Path.GetExtension(limpio);
            limpio = limpio[..(MaxNombre - ext.Length)] + ext;
        }
        return limpio;
    }

    private static async Task<byte[]> LeerAsync(Stream stream)
    {
        using var memoria = new MemoryStream();
        var buffer = new byte[81920];
        int leidos;
        while ((leidos = await stream.ReadAsync(buffer)) > 0)
        {
            if (memoria.Length + leidos > MaxBytes)
                throw new DomainException($"El archivo no puede superar {MaxBytes / (1024 * 1024)} MB");
            memoria.Write(buffer, 0, leidos);
        }
        return memoria.ToArray();
    }

    /// <summary>Images and PDFs must start with their magic bytes, so a renamed file is not stored as something it is not.</summary>
    private static bool FirmaValida(string extension, byte[] b) => extension.ToLowerInvariant() switch
    {
        ".png" => b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
        ".jpg" or ".jpeg" => b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF,
        ".gif" => b.Length >= 6 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x38,
        ".pdf" => b.Length >= 5 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46 && b[4] == 0x2D,
        ".zip" or ".docx" or ".xlsx" or ".pptx" => b.Length >= 4 && b[0] == 0x50 && b[1] == 0x4B,
        _ => true
    };

    private static AdjuntoDto ToDto(AdjuntoTicket a, UsuarioDto? subidoPor = null) => new()
    {
        Id = a.Id,
        TicketId = a.TicketId,
        NombreArchivo = a.NombreArchivo,
        TipoContenido = a.TipoContenido,
        Tamano = a.Tamano,
        SubidoPorId = a.SubidoPorId,
        SubidoPorNombre = subidoPor is not null ? subidoPor.NombreCompleto : $"{a.SubidoPor?.Nombres} {a.SubidoPor?.Apellidos}".Trim(),
        Fecha = a.Fecha
    };
}
