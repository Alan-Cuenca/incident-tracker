using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Application.Mapping;

/// <summary>
/// Explicit entity -> DTO mappings. Navigation properties may not be loaded
/// by the repository, so every access is null-safe.
/// </summary>
public static class TicketMappings
{
    public static TicketDto ToDto(this Ticket ticket) => new()
    {
        Id = ticket.Id,
        Titulo = ticket.Titulo,
        Descripcion = ticket.Descripcion,
        UsuarioCreadorId = ticket.UsuarioCreadorId,
        UsuarioCreadorNombre = NombreCompleto(ticket.UsuarioCreador) ?? string.Empty,
        UsuarioAsignadoId = ticket.UsuarioAsignadoId,
        UsuarioAsignadoNombre = NombreCompleto(ticket.UsuarioAsignado),
        CatalogoServicioId = ticket.CatalogoServicioId,
        CatalogoServicioNombre = ticket.CatalogoServicio?.Nombre ?? string.Empty,
        Estado = ticket.Estado,
        Prioridad = ticket.Prioridad,
        NivelActual = ticket.NivelActual,
        FechaCreacion = ticket.FechaCreacion,
        FechaAsignacion = ticket.FechaAsignacion,
        FechaResolucion = ticket.FechaResolucion,
        FechaVencimientoSLA = ticket.FechaVencimientoSLA,
        FechaVencimientoRespuesta = ticket.FechaVencimientoRespuesta,
        FechaPrimeraRespuesta = ticket.FechaPrimeraRespuesta,
        UsaHorarioLaboral = ticket.UsaHorarioLaboral,
        SlaEnPausa = ticket.FechaInicioPausaSla is not null,
        NotasInternas = ticket.NotasInternas,
        SolucionAplicada = ticket.SolucionAplicada,
        ContadorEscalamiento = ticket.ContadorEscalamiento,
        EsRecurrente = ticket.EsRecurrente,
        Historial = ticket.Historial
            .OrderBy(h => h.FechaAccion).ThenBy(h => h.Id)
            .Select(h => new HistorialTicketDto
            {
                Id = h.Id,
                UsuarioId = h.UsuarioId,
                UsuarioNombre = NombreCompleto(h.Usuario) ?? "Sistema",
                Accion = h.Accion,
                Descripcion = h.Descripcion,
                ValorAnterior = h.ValorAnterior,
                ValorNuevo = h.ValorNuevo,
                FechaAccion = h.FechaAccion
            })
            .ToList()
    };

    public static IEnumerable<TicketDto> ToDtos(this IEnumerable<Ticket> tickets) =>
        tickets.Select(t => t.ToDto()).ToList();

    private static string? NombreCompleto(Usuario? usuario) =>
        usuario is null ? null : $"{usuario.Nombres} {usuario.Apellidos}".Trim();
}
