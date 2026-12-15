using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class CatalogoService(ICatalogoServicioRepository catalogos) : ICatalogoService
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
}
