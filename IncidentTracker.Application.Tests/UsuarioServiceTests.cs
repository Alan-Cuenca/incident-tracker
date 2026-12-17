using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class UsuarioServiceTests
{
    private readonly IUsuarioRepository _usuarios = Substitute.For<IUsuarioRepository>();
    private readonly IRolRepository _roles = Substitute.For<IRolRepository>();
    private readonly UsuarioService _sut;

    public UsuarioServiceTests()
    {
        _usuarios.CreateAsync(Arg.Any<Usuario>()).Returns(c => { var u = c.Arg<Usuario>(); u.Id = 5; return u; });
        _usuarios.UpdateAsync(Arg.Any<Usuario>()).Returns(c => c.Arg<Usuario>());
        _sut = new UsuarioService(_usuarios, _roles, new CreateUsuarioDtoValidator(), new UpdateUsuarioDtoValidator());
    }

    private static CreateUsuarioDto ValidDto() => new()
    {
        IdentityUserId = "abc",
        Nombres = "  Ana ",
        Apellidos = "Pérez",
        Email = "ana@example.com"
    };

    [Fact]
    public async Task Create_MakesTheNewUserARequester_AndTrimsTheNames()
    {
        _roles.GetByTipoAsync(TipoRol.Solicitante).Returns(new[] { new Rol { Id = 3, Nombre = "Solicitante" } });

        await _sut.CreateAsync(ValidDto());

        await _usuarios.Received(1).CreateAsync(Arg.Is<Usuario>(u =>
            u.Nombres == "Ana" &&
            u.UsuarioRoles.Count == 1 && u.UsuarioRoles[0].RolId == 3));
    }

    [Fact]
    public async Task Create_Throws_WhenTheAccountAlreadyHasAUser()
    {
        _usuarios.GetByIdentityUserIdAsync("abc").Returns(new Usuario { Id = 1 });

        await Assert.ThrowsAsync<DomainException>(() => _sut.CreateAsync(ValidDto()));
        await _usuarios.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Theory]
    [InlineData("", "Pérez", "ana@example.com")]
    [InlineData("Ana", "", "ana@example.com")]
    [InlineData("Ana", "Pérez", "no-es-un-correo")]
    public async Task Create_Throws_WhenTheDtoIsInvalid(string nombres, string apellidos, string email)
    {
        var dto = ValidDto();
        dto.Nombres = nombres;
        dto.Apellidos = apellidos;
        dto.Email = email;

        await Assert.ThrowsAsync<DomainException>(() => _sut.CreateAsync(dto));
        await _usuarios.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Delete_Deactivates_InsteadOfRemovingTheRow()
    {
        var usuario = new Usuario { Id = 5, EsActivo = true };
        _usuarios.GetByIdAsync(5).Returns(usuario);

        await _sut.DeleteAsync(5);

        Assert.False(usuario.EsActivo);
        await _usuarios.DidNotReceiveWithAnyArgs().DeleteAsync(default);
    }

    [Fact]
    public async Task Update_Throws_WhenTheUserDoesNotExist()
    {
        _usuarios.GetByIdAsync(404).Returns((Usuario?)null);

        await Assert.ThrowsAsync<DomainException>(() =>
            _sut.UpdateAsync(404, new UpdateUsuarioDto { Nombres = "Ana", Apellidos = "Pérez" }));
    }

    [Fact]
    public async Task Preferences_TheObligatoryNoticesCannotBeHidden_ButTheirEmailCanBeDropped()
    {
        _usuarios.GetByIdAsync(5).Returns(new Usuario { Id = 5 });
        _usuarios.UpdateAsync(Arg.Any<Usuario>()).Returns(c => c.Arg<Usuario>());

        var dto = await _sut.ActualizarPreferenciasAsync(5, true, CategoriaNotificacion.Todas,
            CategoriaNotificacion.Asignacion | CategoriaNotificacion.Comentarios);

        Assert.Equal(CategoriaNotificacion.Resolucion | CategoriaNotificacion.Comentarios | CategoriaNotificacion.ProblemaRecurrente, dto.SinAviso);
        Assert.Equal(CategoriaNotificacion.Asignacion | CategoriaNotificacion.Comentarios, dto.SinCorreo);
        Assert.True(dto.NotificarPorCorreo);
    }

    [Fact]
    public async Task Preferences_ValuesOutsideTheKnownKindsAreDropped()
    {
        _usuarios.GetByIdAsync(5).Returns(new Usuario { Id = 5 });
        _usuarios.UpdateAsync(Arg.Any<Usuario>()).Returns(c => c.Arg<Usuario>());

        var dto = await _sut.ActualizarPreferenciasAsync(5, false, (CategoriaNotificacion)1024 | CategoriaNotificacion.Resolucion, (CategoriaNotificacion)4096);

        Assert.Equal(CategoriaNotificacion.Resolucion, dto.SinAviso);
        Assert.Equal(CategoriaNotificacion.Ninguna, dto.SinCorreo);
    }

    [Fact]
    public async Task Preferences_Throws_WhenTheUserDoesNotExist()
    {
        _usuarios.GetByIdAsync(99).Returns((Usuario?)null);

        await Assert.ThrowsAsync<DomainException>(() => _sut.ActualizarPreferenciasAsync(99, true, CategoriaNotificacion.Ninguna, CategoriaNotificacion.Ninguna));
    }
}
