using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class AdministracionServiceTests
{
    private readonly IUsuarioRepository _usuarios = Substitute.For<IUsuarioRepository>();
    private readonly IRolRepository _roles = Substitute.For<IRolRepository>();
    private readonly ISlaRepository _slas = Substitute.For<ISlaRepository>();
    private readonly ICatalogoServicioRepository _catalogos = Substitute.For<ICatalogoServicioRepository>();
    private readonly AdministracionService _sut;

    private static readonly UsuarioDto Admin = new() { Id = 1, TiposRol = [TipoRol.Administrador] };
    private static readonly UsuarioDto Spoc = new() { Id = 2, TiposRol = [TipoRol.SPOC], PuedeAsignarTickets = true };
    private static readonly UsuarioDto Solicitante = new() { Id = 3, TiposRol = [TipoRol.Solicitante] };

    public AdministracionServiceTests()
    {
        _usuarios.UpdateAsync(Arg.Any<Usuario>()).Returns(c => c.Arg<Usuario>());
        _slas.CreateAsync(Arg.Any<SLA>()).Returns(c => c.Arg<SLA>());
        _slas.UpdateAsync(Arg.Any<SLA>()).Returns(c => c.Arg<SLA>());
        _catalogos.CreateAsync(Arg.Any<CatalogoServicio>()).Returns(c => { var s = c.Arg<CatalogoServicio>(); s.Id = 50; return s; });
        _sut = new AdministracionService(_usuarios, _roles, _slas, _catalogos, new InProcessUnitOfWork(),
            new UpdateUsuarioDtoValidator(), new SaveSlaDtoValidator(), new SaveServicioDtoValidator());
    }

    private static Rol UnRol(int id, TipoRol tipo, NivelSoporte? nivel = null) =>
        new() { Id = id, Nombre = $"Rol {id}", Tipo = tipo, NivelSoporte = nivel, EsActivo = true };

    private Usuario UnUsuario(int id, int carga = 0, params Rol[] roles)
    {
        var u = new Usuario { Id = id, Nombres = "Ana", Apellidos = "Pérez", Email = "ana@test", EsActivo = true, CargaTrabajoActual = carga };
        foreach (var r in roles)
            u.UsuarioRoles.Add(new UsuarioRol { UsuarioId = id, RolId = r.Id, Rol = r });
        _usuarios.GetByIdAsync(id).Returns(u);
        return u;
    }

    private static UpdateUsuarioDto Perfil(bool activo = true) => new() { Nombres = "Ana", Apellidos = "Pérez", EsActivo = activo };

    // ---------- Acceso ----------

    [Fact]
    public async Task EveryOperation_IsForAdministratorsOnly()
    {
        foreach (var actor in new[] { Spoc, Solicitante })
        {
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ListarUsuariosAsync(actor));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ListarRolesAsync(actor));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ActualizarUsuarioAsync(actor, 5, Perfil()));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.CambiarRolesAsync(actor, 5, [1]));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ListarSlasAsync(actor));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.GuardarSlaAsync(actor, new SaveSlaDto()));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.ListarServiciosAsync(actor));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.GuardarServicioAsync(actor, new SaveServicioDto()));
        }
        await _usuarios.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
        await _usuarios.DidNotReceiveWithAnyArgs().ReemplazarRolesAsync(default, default!);
    }

    // ---------- Usuarios ----------

    [Fact]
    public async Task ActualizarUsuario_RejectsInvalidData()
    {
        UnUsuario(5);
        await Assert.ThrowsAsync<DomainException>(() =>
            _sut.ActualizarUsuarioAsync(Admin, 5, new UpdateUsuarioDto { Nombres = "", Apellidos = "x" }));
    }

    [Fact]
    public async Task ActualizarUsuario_SavesTheProfile()
    {
        var u = UnUsuario(5);

        await _sut.ActualizarUsuarioAsync(Admin, 5, new UpdateUsuarioDto { Nombres = " Luisa ", Apellidos = "Mora", Cargo = "Docente", EsActivo = true });

        Assert.Equal("Luisa", u.Nombres);
        Assert.Equal("Docente", u.Cargo);
    }

    [Fact]
    public async Task ActualizarUsuario_AnAdminCannotDeactivateTheirOwnAccount()
    {
        UnUsuario(Admin.Id);

        var ex = await Assert.ThrowsAsync<DomainException>(() => _sut.ActualizarUsuarioAsync(Admin, Admin.Id, Perfil(activo: false)));

        Assert.Contains("propia cuenta", ex.Message);
    }

    [Fact]
    public async Task ActualizarUsuario_CannotDeactivateSomeoneStillHoldingTickets()
    {
        var u = UnUsuario(5, carga: 3);

        var ex = await Assert.ThrowsAsync<DomainException>(() => _sut.ActualizarUsuarioAsync(Admin, 5, Perfil(activo: false)));

        Assert.Contains("3 ticket", ex.Message);
        Assert.True(u.EsActivo);
    }

    [Fact]
    public async Task ActualizarUsuario_DeactivatesAnAgentWithNoOpenTickets()
    {
        var u = UnUsuario(5, carga: 0);

        await _sut.ActualizarUsuarioAsync(Admin, 5, Perfil(activo: false));

        Assert.False(u.EsActivo);
    }

    [Fact]
    public async Task ActualizarUsuario_ReactivatingNeedsNoChecks()
    {
        var u = UnUsuario(5, carga: 2);
        u.EsActivo = false;

        await _sut.ActualizarUsuarioAsync(Admin, 5, Perfil(activo: true));

        Assert.True(u.EsActivo);
    }

    // ---------- Roles ----------

    [Fact]
    public async Task CambiarRoles_ReplacesTheRoles()
    {
        UnUsuario(5);
        var soporte = UnRol(2, TipoRol.SoporteTecnico, NivelSoporte.Experto);
        _roles.GetByIdAsync(2).Returns(soporte);

        await _sut.CambiarRolesAsync(Admin, 5, [2, 2]);

        await _usuarios.Received(1).ReemplazarRolesAsync(5, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Count == 1 && ids.Contains(2)));
    }

    [Fact]
    public async Task CambiarRoles_NeedsAtLeastOneRole()
    {
        UnUsuario(5);
        await Assert.ThrowsAsync<DomainException>(() => _sut.CambiarRolesAsync(Admin, 5, []));
        await _usuarios.DidNotReceiveWithAnyArgs().ReemplazarRolesAsync(default, default!);
    }

    [Fact]
    public async Task CambiarRoles_RejectsUnknownOrInactiveRoles()
    {
        UnUsuario(5);
        _roles.GetByIdAsync(9).Returns((Rol?)null);
        var inactivo = UnRol(8, TipoRol.SPOC); inactivo.EsActivo = false;
        _roles.GetByIdAsync(8).Returns(inactivo);

        await Assert.ThrowsAsync<DomainException>(() => _sut.CambiarRolesAsync(Admin, 5, [9]));
        await Assert.ThrowsAsync<DomainException>(() => _sut.CambiarRolesAsync(Admin, 5, [8]));
    }

    [Fact]
    public async Task CambiarRoles_AnAdminCannotRemoveTheirOwnAdministratorRole()
    {
        UnUsuario(Admin.Id);
        _roles.GetByIdAsync(1).Returns(UnRol(1, TipoRol.Solicitante));

        var ex = await Assert.ThrowsAsync<DomainException>(() => _sut.CambiarRolesAsync(Admin, Admin.Id, [1]));

        Assert.Contains("administrador", ex.Message);
    }

    [Fact]
    public async Task CambiarRoles_CannotStripTheSupportRoleFromAnAgentHoldingTickets()
    {
        var experto = UnRol(2, TipoRol.SoporteTecnico, NivelSoporte.Experto);
        UnUsuario(5, carga: 2, experto);
        _roles.GetByIdAsync(1).Returns(UnRol(1, TipoRol.Solicitante));

        await Assert.ThrowsAsync<DomainException>(() => _sut.CambiarRolesAsync(Admin, 5, [1]));
        await _usuarios.DidNotReceiveWithAnyArgs().ReemplazarRolesAsync(default, default!);
    }

    // ---------- SLAs ----------

    private static SaveSlaDto UnSla(int id = 0, PrioridadTicket prioridad = PrioridadTicket.Media, bool activo = true) => new()
    {
        Id = id, Nombre = "Estándar", Descripcion = "Para todo", TiempoRespuestaHoras = 4, TiempoResolucionHoras = 24,
        PrioridadAplicable = prioridad, EsActivo = activo
    };

    [Theory]
    [InlineData("", 4, 24)]
    [InlineData("Ok", 0, 24)]
    [InlineData("Ok", 4, 0)]
    [InlineData("Ok", 30, 24)] // first response later than the resolution
    public async Task GuardarSla_RejectsInvalidValues(string nombre, int respuesta, int resolucion)
    {
        var dto = UnSla(); dto.Nombre = nombre; dto.TiempoRespuestaHoras = respuesta; dto.TiempoResolucionHoras = resolucion;

        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarSlaAsync(Admin, dto));
        await _slas.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task GuardarSla_CreatesANewOne()
    {
        _slas.GetAllAsync().Returns(Array.Empty<SLA>());

        var creado = await _sut.GuardarSlaAsync(Admin, UnSla());

        Assert.Equal("Estándar", creado.Nombre);
        await _slas.Received(1).CreateAsync(Arg.Is<SLA>(s => s.TiempoResolucionHoras == 24 && s.PrioridadAplicable == PrioridadTicket.Media));
    }

    [Fact]
    public async Task GuardarSla_RejectsADuplicateName_IgnoringCase()
    {
        _slas.GetAllAsync().Returns(new[] { new SLA { Id = 4, Nombre = "ESTÁNDAR", PrioridadAplicable = PrioridadTicket.Baja } });

        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarSlaAsync(Admin, UnSla()));
    }

    [Fact]
    public async Task GuardarSla_OnlyOneActiveSlaPerPriority()
    {
        _slas.GetAllAsync().Returns(new[] { new SLA { Id = 4, Nombre = "Otro", PrioridadAplicable = PrioridadTicket.Media, EsActivo = true } });

        var ex = await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarSlaAsync(Admin, UnSla()));
        Assert.Contains("SLA activo", ex.Message);

        // An inactive one for the same priority is fine.
        var inactivo = await _sut.GuardarSlaAsync(Admin, UnSla(activo: false));
        Assert.False(inactivo.EsActivo);
    }

    [Fact]
    public async Task GuardarSla_EditingAnSlaDoesNotCollideWithItself()
    {
        var existente = new SLA { Id = 4, Nombre = "Estándar", PrioridadAplicable = PrioridadTicket.Media, EsActivo = true };
        _slas.GetAllAsync().Returns(new[] { existente });
        _slas.GetByIdAsync(4).Returns(existente);

        var dto = UnSla(id: 4); dto.TiempoResolucionHoras = 48;
        await _sut.GuardarSlaAsync(Admin, dto);

        Assert.Equal(48, existente.TiempoResolucionHoras);
        await _slas.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    // ---------- Catálogo ----------

    private static SaveServicioDto UnServicio(int id = 0) => new()
    {
        Id = id, Nombre = "VPN", Descripcion = "Acceso remoto", Area = "Redes", ResponsableId = 5, SlaId = 4
    };

    private void ResponsableYSlaExisten()
    {
        UnUsuario(5);
        _slas.GetByIdAsync(4).Returns(new SLA { Id = 4, Nombre = "Alto" });
        _catalogos.GetAllAsync().Returns(Array.Empty<CatalogoServicio>());
        _catalogos.GetByIdAsync(50).Returns(c => new CatalogoServicio { Id = 50, Nombre = "VPN", SLAId = 4 });
    }

    [Fact]
    public async Task GuardarServicio_CreatesIt()
    {
        ResponsableYSlaExisten();

        var creado = await _sut.GuardarServicioAsync(Admin, UnServicio());

        Assert.Equal(50, creado.Id);
        await _catalogos.Received(1).CreateAsync(Arg.Is<CatalogoServicio>(c => c.Nombre == "VPN" && c.ResponsableId == 5 && c.SLAId == 4));
    }

    [Fact]
    public async Task GuardarServicio_NeedsAnActiveResponsibleUser()
    {
        ResponsableYSlaExisten();
        _usuarios.GetByIdAsync(5).Returns(new Usuario { Id = 5, EsActivo = false });

        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarServicioAsync(Admin, UnServicio()));
        _usuarios.GetByIdAsync(5).Returns((Usuario?)null);
        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarServicioAsync(Admin, UnServicio()));
    }

    [Fact]
    public async Task GuardarServicio_NeedsAnExistingSla()
    {
        ResponsableYSlaExisten();
        _slas.GetByIdAsync(4).Returns((SLA?)null);

        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarServicioAsync(Admin, UnServicio()));
    }

    [Fact]
    public async Task GuardarServicio_RejectsADuplicateName()
    {
        ResponsableYSlaExisten();
        _catalogos.GetAllAsync().Returns(new[] { new CatalogoServicio { Id = 9, Nombre = "vpn" } });

        await Assert.ThrowsAsync<DomainException>(() => _sut.GuardarServicioAsync(Admin, UnServicio()));
    }

    [Fact]
    public async Task GuardarServicio_EditsAnExistingOne_AndCanDeactivateIt()
    {
        ResponsableYSlaExisten();
        var existente = new CatalogoServicio { Id = 9, Nombre = "VPN vieja", SLAId = 1, EsActivo = true };
        _catalogos.GetByIdAsync(9).Returns(existente);

        var dto = UnServicio(9); dto.EsActivo = false;
        await _sut.GuardarServicioAsync(Admin, dto);

        Assert.Equal("VPN", existente.Nombre);
        Assert.Equal(4, existente.SLAId);
        Assert.False(existente.EsActivo);
        await _catalogos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }
}
