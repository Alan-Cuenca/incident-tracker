using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class CatalogoService(ICatalogoServicioRepository catalogos, ISlaRepository slas) : ICatalogoService
{
    public async Task<IEnumerable<CatalogoServicioDto>> GetActivosAsync() =>
        (await catalogos.GetActivosAsync())
            .Select(c => new CatalogoServicioDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Descripcion = c.Descripcion,
                Area = c.Area,
                SlaNombre = c.SLA?.Nombre ?? string.Empty,
                TiempoRespuestaHoras = c.SLA?.TiempoRespuestaHoras ?? 0,
                TiempoResolucionHoras = c.SLA?.TiempoResolucionHoras ?? 0
            })
            .ToList();

    public async Task<PlazoSlaDto?> GetPlazoAsync(int catalogoId, PrioridadTicket prioridad)
    {
        var catalogo = await catalogos.GetByIdAsync(catalogoId);
        if (catalogo is null)
            return null;

        var sla = await slas.GetActivoPorPrioridadAsync(prioridad) ?? catalogo.SLA;
        return new PlazoSlaDto
        {
            SlaNombre = sla.Nombre,
            TiempoRespuestaHoras = sla.TiempoRespuestaHoras,
            TiempoResolucionHoras = sla.TiempoResolucionHoras,
            UsaHorarioLaboral = sla.UsaHorarioLaboral
        };
    }
}
