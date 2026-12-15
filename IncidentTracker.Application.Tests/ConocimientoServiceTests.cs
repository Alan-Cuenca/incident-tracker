using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class ConocimientoServiceTests
{
    private readonly IArticuloBDCRepository _articulos = Substitute.For<IArticuloBDCRepository>();
    private readonly ITicketService _tickets = Substitute.For<ITicketService>();
    private readonly ConocimientoService _sut;

    private static readonly UsuarioDto Solicitante = new() { Id = 10, TiposRol = [TipoRol.Solicitante] };
    private static readonly UsuarioDto Tecnico = new() { Id = 7, TiposRol = [TipoRol.SoporteTecnico] };
    private static readonly UsuarioDto OtroTecnico = new() { Id = 8, TiposRol = [TipoRol.SoporteTecnico] };
    private static readonly UsuarioDto Spoc = new() { Id = 3, TiposRol = [TipoRol.SPOC], PuedeAsignarTickets = true };

    public ConocimientoServiceTests()
    {
        _articulos.CreateAsync(Arg.Any<ArticuloBDC>()).Returns(c => { var a = c.Arg<ArticuloBDC>(); a.Id = 100; return a; });
        _articulos.UpdateAsync(Arg.Any<ArticuloBDC>()).Returns(c => c.Arg<ArticuloBDC>());
        _sut = new ConocimientoService(_articulos, _tickets, new SaveArticuloDtoValidator(), new InProcessUnitOfWork());
    }

    private static ArticuloBDC Articulo(int id, bool publico = true, int autor = 7, string categoria = "Red", int usos = 0) => new()
    {
        Id = id, Titulo = $"Artículo {id}", Contenido = "contenido", PalabrasClave = "red wifi", Categoria = categoria,
        EsPublico = publico, AutorId = autor, ContadorUsos = usos
    };

    private static TicketDto UnTicket(int? asignado = 7, EstadoTicket estado = EstadoTicket.Asignado) => new()
    {
        Id = 1, Titulo = "No hay internet en el laboratorio", Descripcion = "La red wifi no responde", UsuarioCreadorId = 10,
        UsuarioAsignadoId = asignado, Estado = estado
    };

    private static SaveArticuloDto Nuevo() => new() { Titulo = "Reiniciar el switch", Contenido = "Pasos…", Categoria = "Red", PalabrasClave = "switch" };

    // ---------- Visibilidad ----------

    [Fact]
    public async Task Listar_TheRequesterOnlySeesPublicArticles_SupportSeesAll()
    {
        _articulos.GetAllAsync().Returns(new[] { Articulo(1), Articulo(2, publico: false) });

        Assert.Equal([1], (await _sut.ListarAsync(Solicitante)).Select(a => a.Id));
        Assert.Equal([1, 2], (await _sut.ListarAsync(Tecnico)).Select(a => a.Id));
    }

    [Fact]
    public async Task Listar_WithSearchText_UsesTheSearch_AndStillHidesPrivateOnes()
    {
        _articulos.BuscarAsync("wifi").Returns(new[] { Articulo(1), Articulo(2, publico: false) });

        var resultado = await _sut.ListarAsync(Solicitante, "wifi");

        Assert.Equal([1], resultado.Select(a => a.Id));
        await _articulos.DidNotReceive().GetAllAsync();
    }

    [Fact]
    public async Task Listar_FiltersByCategory()
    {
        _articulos.GetAllAsync().Returns(new[] { Articulo(1, categoria: "Red"), Articulo(2, categoria: "Correo") });

        Assert.Equal([2], (await _sut.ListarAsync(Tecnico, categoria: "Correo")).Select(a => a.Id));
    }

    [Fact]
    public async Task Categorias_NeverRevealTheCategoryOfAPrivateArticle()
    {
        _articulos.GetAllAsync().Returns(new[] { Articulo(1, categoria: "Red"), Articulo(2, publico: false, categoria: "Seguridad interna") });

        Assert.Equal(["Red"], await _sut.CategoriasAsync(Solicitante));
        Assert.Equal(["Red", "Seguridad interna"], await _sut.CategoriasAsync(Tecnico));
    }

    [Fact]
    public async Task Get_APrivateArticleLooksMissingToTheRequester()
    {
        _articulos.GetByIdAsync(2).Returns(Articulo(2, publico: false));

        Assert.Null(await _sut.GetAsync(Solicitante, 2));
        Assert.NotNull(await _sut.GetAsync(Tecnico, 2));
    }

    // ---------- Escritura ----------

    [Fact]
    public async Task Guardar_ARequesterCannotWriteArticles()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.GuardarAsync(Solicitante, Nuevo()));
        await _articulos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Guardar_SupportCreatesAnArticleAuthoredByThem()
    {
        await _sut.GuardarAsync(Tecnico, Nuevo());

        await _articulos.Received(1).CreateAsync(Arg.Is<ArticuloBDC>(a => a.AutorId == 7 && a.Titulo == "Reiniciar el switch"));
    }

    [Theory]
    [InlineData("", "x", "Red")]
    [InlineData("t", "", "Red")]
    [InlineData("t", "x", "")]
    public async Task Guardar_RejectsMissingFields(string titulo, string contenido, string categoria)
    {
        var dto = Nuevo(); dto.Titulo = titulo; dto.Contenido = contenido; dto.Categoria = categoria;

        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarAsync(Tecnico, dto));
        await _articulos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Guardar_OnlyTheAuthorOrASupervisorEditsAnArticle()
    {
        _articulos.GetByIdAsync(5).Returns(Articulo(5, autor: 7));
        var dto = Nuevo(); dto.Id = 5;

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.GuardarAsync(OtroTecnico, dto));
        await _sut.GuardarAsync(Tecnico, dto);
        await _sut.GuardarAsync(Spoc, dto);

        await _articulos.Received(2).UpdateAsync(Arg.Any<ArticuloBDC>());
    }

    [Fact]
    public async Task Eliminar_OnlyTheAuthorOrASupervisor()
    {
        _articulos.GetByIdAsync(5).Returns(Articulo(5, autor: 7));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.EliminarAsync(OtroTecnico, 5));
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.EliminarAsync(Solicitante, 5));
        await _articulos.DidNotReceiveWithAnyArgs().DeleteAsync(default);

        await _sut.EliminarAsync(Tecnico, 5);
        await _articulos.Received(1).DeleteAsync(5);
    }

    // ---------- Artículos de un ticket ----------

    [Fact]
    public async Task DeTicket_TheRequesterSeesOnlyThePublicLinkedArticles()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket());
        _articulos.GetByTicketAsync(1).Returns(new[] { Articulo(1), Articulo(2, publico: false) });

        Assert.Equal([1], (await _sut.DeTicketAsync(Solicitante, 1)).Select(a => a.Id));
        Assert.Equal([1, 2], (await _sut.DeTicketAsync(Tecnico, 1)).Select(a => a.Id));
    }

    [Fact]
    public async Task DeTicket_SomeoneElsesTicketLooksMissing()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket());

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.DeTicketAsync(new UsuarioDto { Id = 99, TiposRol = [TipoRol.Solicitante] }, 1));
    }

    [Fact]
    public async Task Sugeridos_AreForSupportOnly()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket());

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.SugeridosParaTicketAsync(Solicitante, 1));
    }

    [Fact]
    public async Task Sugeridos_RankByMatchingWords_SkipLinkedOnes_AndUseTheTicketText()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket());
        _articulos.GetByTicketAsync(1).Returns(new[] { Articulo(3) }); // already linked
        var wifi = Articulo(1); var red = Articulo(2); var enlazado = Articulo(3);
        _articulos.BuscarAsync("internet").Returns(new[] { red });
        _articulos.BuscarAsync("laboratorio").Returns(Array.Empty<ArticuloBDC>());
        _articulos.BuscarAsync("wifi").Returns(new[] { wifi, enlazado });
        _articulos.BuscarAsync("responde").Returns(new[] { wifi });
        _articulos.BuscarAsync("red").Returns(Array.Empty<ArticuloBDC>()); // too short to be searched: never asked

        var resultado = (await _sut.SugeridosParaTicketAsync(Tecnico, 1)).ToList();

        Assert.Equal([1, 2], resultado.Select(a => a.Id)); // wifi matches two words, red one; the linked one is gone
        await _articulos.DidNotReceive().BuscarAsync("red");
    }

    [Fact]
    public async Task Vincular_TheAssignedAgentLinksAnArticle()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket(asignado: 7));
        _articulos.GetByIdAsync(5).Returns(Articulo(5));
        _articulos.VincularATicketAsync(5, 1).Returns(true);

        await _sut.VincularATicketAsync(Tecnico, 1, 5);

        await _articulos.Received(1).VincularATicketAsync(5, 1);
    }

    [Fact]
    public async Task Vincular_ANonAssignedAgentOrTheRequesterCannot()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket(asignado: 7));
        _articulos.GetByIdAsync(5).Returns(Articulo(5));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.VincularATicketAsync(OtroTecnico, 1, 5));
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.VincularATicketAsync(Solicitante, 1, 5));
        await _articulos.DidNotReceiveWithAnyArgs().VincularATicketAsync(default, default);
    }

    [Fact]
    public async Task Vincular_ASupervisorCan_AndAlreadyLinkedIsReported()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket(asignado: 7));
        _articulos.GetByIdAsync(5).Returns(Articulo(5));
        _articulos.VincularATicketAsync(5, 1).Returns(false);

        await Assert.ThrowsAsync<DomainException>(() => _sut.VincularATicketAsync(Spoc, 1, 5));
    }

    [Fact]
    public async Task Vincular_OnAFinishedTicketIsNotAllowed()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket(asignado: 7, estado: EstadoTicket.Cerrado));
        _articulos.GetByIdAsync(5).Returns(Articulo(5));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.VincularATicketAsync(Tecnico, 1, 5));
    }

    [Fact]
    public async Task Desvincular_FollowsTheSameRule()
    {
        _tickets.GetByIdAsync(1).Returns(UnTicket(asignado: 7));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.DesvincularDeTicketAsync(OtroTecnico, 1, 5));
        await _sut.DesvincularDeTicketAsync(Tecnico, 1, 5);

        await _articulos.Received(1).DesvincularDeTicketAsync(5, 1);
    }

    // ---------- Calificaciones ----------

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public async Task Calificar_RejectsValuesOutsideOneToFive(int valor)
    {
        _articulos.GetByIdAsync(1).Returns(Articulo(1));

        await Assert.ThrowsAsync<DomainException>(() => _sut.CalificarAsync(Solicitante, 1, valor));
        await _articulos.DidNotReceiveWithAnyArgs().CalificarAsync(default, default, default);
    }

    [Fact]
    public async Task Calificar_StoresTheRating_AndReturnsTheArticleWithTheUsersOwnRating()
    {
        _articulos.GetByIdAsync(1).Returns(Articulo(1));
        _articulos.GetCalificacionAsync(1, 10).Returns(4);

        var dto = await _sut.CalificarAsync(Solicitante, 1, 4);

        await _articulos.Received(1).CalificarAsync(1, 10, 4);
        Assert.Equal(4, dto.MiCalificacion);
    }

    [Fact]
    public async Task Calificar_AnArticleTheUserCannotReadLooksLikeOneThatDoesNotExist()
    {
        _articulos.GetByIdAsync(2).Returns(Articulo(2, publico: false));

        await Assert.ThrowsAsync<DomainException>(() => _sut.CalificarAsync(Solicitante, 2, 5));
        await _articulos.DidNotReceiveWithAnyArgs().CalificarAsync(default, default, default);
    }

    [Fact]
    public async Task Get_CarriesTheAverageAndTheUsersRating()
    {
        var articulo = Articulo(1);
        articulo.CalificacionPromedio = 4.5;
        articulo.NumeroCalificaciones = 2;
        _articulos.GetByIdAsync(1).Returns(articulo);
        _articulos.GetCalificacionAsync(1, 10).Returns((int?)null);

        var dto = (await _sut.GetAsync(Solicitante, 1))!;

        Assert.Equal(4.5, dto.CalificacionPromedio);
        Assert.Equal(2, dto.NumeroCalificaciones);
        Assert.Null(dto.MiCalificacion);
    }
}
