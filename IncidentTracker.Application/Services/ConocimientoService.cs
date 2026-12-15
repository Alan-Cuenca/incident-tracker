using FluentValidation;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Security;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class ConocimientoService : IConocimientoService
{
    private readonly IArticuloBDCRepository _articulos;
    private readonly ITicketService _tickets;
    private readonly IValidator<SaveArticuloDto> _validator;
    private readonly IUnitOfWork _uow;

    public ConocimientoService(
        IArticuloBDCRepository articulos,
        ITicketService tickets,
        IValidator<SaveArticuloDto> validator,
        IUnitOfWork uow)
    {
        _articulos = articulos;
        _tickets = tickets;
        _validator = validator;
        _uow = uow;
    }

    public async Task<IEnumerable<ArticuloDto>> ListarAsync(UsuarioDto actor, string? busqueda = null, string? categoria = null)
    {
        var articulos = string.IsNullOrWhiteSpace(busqueda)
            ? await _articulos.GetAllAsync()
            : await _articulos.BuscarAsync(busqueda);

        return articulos
            .Select(ToDto)
            .Where(a => ArticuloPermissions.PuedeVer(actor, a))
            .Where(a => string.IsNullOrWhiteSpace(categoria) || a.Categoria == categoria)
            .ToList();
    }

    public async Task<IEnumerable<string>> CategoriasAsync(UsuarioDto actor)
    {
        // Categories of articles the user can actually read, so a private one never leaks through its category.
        var visibles = await ListarAsync(actor);
        return visibles.Select(a => a.Categoria).Distinct().OrderBy(c => c).ToList();
    }

    public async Task<ArticuloDto?> GetAsync(UsuarioDto actor, int id)
    {
        var articulo = await _articulos.GetByIdAsync(id);
        var dto = articulo is null ? null : ToDto(articulo);
        if (dto is null || !ArticuloPermissions.PuedeVer(actor, dto))
            return null;

        dto.MiCalificacion = await _articulos.GetCalificacionAsync(id, actor.Id);
        return dto;
    }

    public Task<ArticuloDto> CalificarAsync(UsuarioDto actor, int articuloId, int valor) => _uow.ExecuteAsync(async () =>
    {
        if (valor is < 1 or > 5)
            throw new DomainException("La calificación va de 1 a 5");

        // An article the user cannot read looks the same as one that does not exist.
        var articulo = await GetAsync(actor, articuloId) ?? throw new DomainException("Artículo no encontrado");
        await _articulos.CalificarAsync(articulo.Id, actor.Id, valor);

        return await GetAsync(actor, articuloId) ?? throw new DomainException("Artículo no encontrado");
    });

    public Task<ArticuloDto> GuardarAsync(UsuarioDto actor, SaveArticuloDto dto) => _uow.ExecuteAsync(async () =>
    {
        if (!ArticuloPermissions.PuedeCrear(actor))
            throw new AccesoDenegadoException();

        var validacion = await _validator.ValidateAsync(dto);
        if (!validacion.IsValid)
            throw new DomainException(string.Join("; ", validacion.Errors.Select(e => e.ErrorMessage)));

        if (dto.Id == 0)
        {
            var nuevo = await _articulos.CreateAsync(new ArticuloBDC
            {
                Titulo = dto.Titulo.Trim(),
                Contenido = dto.Contenido.Trim(),
                PalabrasClave = dto.PalabrasClave.Trim(),
                Categoria = dto.Categoria.Trim(),
                EsPublico = dto.EsPublico,
                AutorId = actor.Id
            });
            return ToDto(await _articulos.GetByIdAsync(nuevo.Id) ?? nuevo);
        }

        var articulo = await _articulos.GetByIdAsync(dto.Id) ?? throw new DomainException("Artículo no encontrado");
        if (!ArticuloPermissions.PuedeEditar(actor, ToDto(articulo)))
            throw new AccesoDenegadoException();

        articulo.Titulo = dto.Titulo.Trim();
        articulo.Contenido = dto.Contenido.Trim();
        articulo.PalabrasClave = dto.PalabrasClave.Trim();
        articulo.Categoria = dto.Categoria.Trim();
        articulo.EsPublico = dto.EsPublico;
        return ToDto(await _articulos.UpdateAsync(articulo));
    });

    public async Task EliminarAsync(UsuarioDto actor, int id)
    {
        var articulo = await _articulos.GetByIdAsync(id) ?? throw new DomainException("Artículo no encontrado");
        if (!ArticuloPermissions.PuedeEditar(actor, ToDto(articulo)))
            throw new AccesoDenegadoException();

        await _articulos.DeleteAsync(id);
    }

    // ---------- Artículos de un ticket ----------

    public async Task<IEnumerable<ArticuloDto>> DeTicketAsync(UsuarioDto actor, int ticketId)
    {
        await RequireVerTicketAsync(actor, ticketId);
        return (await _articulos.GetByTicketAsync(ticketId))
            .Select(ToDto)
            .Where(a => ArticuloPermissions.PuedeVer(actor, a))
            .ToList();
    }

    public async Task<IEnumerable<ArticuloDto>> SugeridosParaTicketAsync(UsuarioDto actor, int ticketId)
    {
        var ticket = await RequireVerTicketAsync(actor, ticketId);
        if (!actor.VeTodosLosTickets)
            throw new AccesoDenegadoException();

        var vinculados = (await _articulos.GetByTicketAsync(ticketId)).Select(a => a.Id).ToHashSet();

        // Rank by how many of the ticket's words each article contains, then by how often it helped before.
        var palabras = $"{ticket.Titulo} {ticket.Descripcion}"
            .Split(new[] { ' ', '.', ',', ';', ':', '!', '?', '\n', '\r', '(', ')' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.ToLowerInvariant())
            .Where(p => p.Length > 3)
            .Distinct()
            .Take(8);

        var aciertos = new Dictionary<int, (ArticuloBDC Articulo, int Puntos)>();
        foreach (var palabra in palabras)
        {
            foreach (var a in await _articulos.BuscarAsync(palabra))
            {
                var actual = aciertos.TryGetValue(a.Id, out var previo) ? previo.Puntos : 0;
                aciertos[a.Id] = (a, actual + 1);
            }
        }

        return aciertos.Values
            .Where(x => !vinculados.Contains(x.Articulo.Id))
            .OrderByDescending(x => x.Puntos).ThenByDescending(x => x.Articulo.ContadorUsos)
            .Take(5)
            .Select(x => ToDto(x.Articulo))
            .ToList();
    }

    public Task VincularATicketAsync(UsuarioDto actor, int ticketId, int articuloId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await RequireVerTicketAsync(actor, ticketId);
        RequireTrabajarTicket(actor, ticket);

        var articulo = await GetAsync(actor, articuloId) ?? throw new DomainException("Artículo no encontrado");
        if (!await _articulos.VincularATicketAsync(articulo.Id, ticketId))
            throw new DomainException("El artículo ya está vinculado a este ticket");
    });

    public Task DesvincularDeTicketAsync(UsuarioDto actor, int ticketId, int articuloId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await RequireVerTicketAsync(actor, ticketId);
        RequireTrabajarTicket(actor, ticket);
        await _articulos.DesvincularDeTicketAsync(articuloId, ticketId);
    });

    private async Task<TicketDto> RequireVerTicketAsync(UsuarioDto actor, int ticketId)
    {
        var ticket = await _tickets.GetByIdAsync(ticketId);
        // A ticket the user cannot see looks the same as one that does not exist.
        if (ticket is null || !TicketPermissions.PuedeVer(actor, ticket))
            throw new TicketValidationException("Ticket no encontrado");
        return ticket;
    }

    /// <summary>Linking a solution article is part of working the ticket (resolve permission).</summary>
    private static void RequireTrabajarTicket(UsuarioDto actor, TicketDto ticket)
    {
        if (!TicketPermissions.PuedeResolver(actor, ticket))
            throw new AccesoDenegadoException();
    }

    private static ArticuloDto ToDto(ArticuloBDC a) => new()
    {
        Id = a.Id,
        Titulo = a.Titulo,
        Contenido = a.Contenido,
        PalabrasClave = a.PalabrasClave,
        Categoria = a.Categoria,
        AutorId = a.AutorId,
        AutorNombre = a.Autor is null ? string.Empty : $"{a.Autor.Nombres} {a.Autor.Apellidos}".Trim(),
        FechaCreacion = a.FechaCreacion,
        FechaActualizacion = a.FechaActualizacion,
        EsPublico = a.EsPublico,
        ContadorUsos = a.ContadorUsos,
        CalificacionPromedio = a.CalificacionPromedio,
        NumeroCalificaciones = a.NumeroCalificaciones
    };
}
