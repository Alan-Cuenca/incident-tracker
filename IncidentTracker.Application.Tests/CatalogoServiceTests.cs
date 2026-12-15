using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class CatalogoServiceTests
{
    private readonly ICatalogoServicioRepository _catalogos = Substitute.For<ICatalogoServicioRepository>();
    private readonly ISlaRepository _slas = Substitute.For<ISlaRepository>();
    private readonly CatalogoService _sut;

    public CatalogoServiceTests()
    {
        _sut = new CatalogoService(_catalogos, _slas);
        _catalogos.GetByIdAsync(1).Returns(new CatalogoServicio
        {
            Id = 1, SLA = new SLA { Nombre = "Estándar", TiempoRespuestaHoras = 4, TiempoResolucionHoras = 24 }
        });
    }

    [Fact]
    public async Task Plazo_UsesTheSlaOfThePriority_WhenThereIsOne()
    {
        _slas.GetActivoPorPrioridadAsync(PrioridadTicket.Urgente).Returns(new SLA { Nombre = "Urgente", TiempoRespuestaHoras = 1, TiempoResolucionHoras = 2 });

        var plazo = await _sut.GetPlazoAsync(1, PrioridadTicket.Urgente);

        Assert.Equal("Urgente", plazo!.SlaNombre);
        Assert.Equal(1, plazo.TiempoRespuestaHoras);
        Assert.Equal(2, plazo.TiempoResolucionHoras);
    }

    [Fact]
    public async Task Plazo_FallsBackToTheServiceSla()
    {
        var plazo = await _sut.GetPlazoAsync(1, PrioridadTicket.Media);

        Assert.Equal("Estándar", plazo!.SlaNombre);
        Assert.Equal(24, plazo.TiempoResolucionHoras);
    }

    [Fact]
    public async Task Plazo_IsNullForAnUnknownService()
    {
        _catalogos.GetByIdAsync(99).Returns((CatalogoServicio?)null);

        Assert.Null(await _sut.GetPlazoAsync(99, PrioridadTicket.Media));
    }
}
