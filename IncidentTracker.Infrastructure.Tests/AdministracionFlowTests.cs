using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Mapping;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class AdministracionFlowTests : IDisposable
{
    private readonly TestDb _testDb = new();

    public void Dispose() => _testDb.Dispose();

    private sealed class Servicio(AdministracionService sut, ApplicationDbContext db) : IDisposable
    {
        public AdministracionService Sut => sut;
        public void Dispose() => db.Dispose();
    }

    private Servicio Nuevo()
    {
        var db = _testDb.NewContext();
        return new Servicio(new AdministracionService(new UsuarioRepository(db), new RolRepository(db), new SlaRepository(db),
            new CatalogoServicioRepository(db), new EfUnitOfWork(db),
            new UpdateUsuarioDtoValidator(), new SaveSlaDtoValidator(), new SaveServicioDtoValidator()), db);
    }

    private UsuarioDto UnAdmin()
    {
        using var db = _testDb.NewContext();
        var rol = new Rol { Nombre = "Admin", Descripcion = "t", Tipo = TipoRol.Administrador, EsActivo = true };
        db.RolesDominio.Add(rol);
        db.SaveChanges();
        var admin = _testDb.AddUsuario(db, "Root", rol);
        return db.Usuarios.Where(u => u.Id == admin.Id).Include(u => u.UsuarioRoles).ThenInclude(ur => ur.Rol).Single().ToDto();
    }

    [Fact]
    public async Task Roles_AreReplacedInTheDatabase_AndTheAgentBecomesAssignable()
    {
        var admin = UnAdmin();
        int usuarioId, expertoRolId;
        using (var db = _testDb.NewContext())
        {
            usuarioId = _testDb.AddUsuario(db, "Ana").Id;
            expertoRolId = _testDb.AddRolSoporte(db, NivelSoporte.Experto).Id;
        }

        using (var s = Nuevo())
        {
            var resultado = await s.Sut.CambiarRolesAsync(admin, usuarioId, [expertoRolId]);
            Assert.Equal([expertoRolId], resultado.RolIds);
        }

        using (var db = _testDb.NewContext())
        {
            var siguiente = await new UsuarioRepository(db).GetSiguienteParaAsignacionAsync(NivelSoporte.Experto);
            Assert.Equal(usuarioId, siguiente!.Id);
        }

        // Swap the role for another one: the old link is gone.
        int tecnicoRolId;
        using (var db = _testDb.NewContext())
            tecnicoRolId = _testDb.AddRolSoporte(db, NivelSoporte.Tecnico).Id;
        using (var s = Nuevo())
            await s.Sut.CambiarRolesAsync(admin, usuarioId, [tecnicoRolId]);

        using var verificacion = _testDb.NewContext();
        Assert.Equal([tecnicoRolId], verificacion.UsuarioRoles.Where(ur => ur.UsuarioId == usuarioId).Select(ur => ur.RolId).ToList());
    }

    [Fact]
    public async Task DeactivatedUser_IsNoLongerOfferedForAssignment()
    {
        var admin = UnAdmin();
        int usuarioId;
        using (var db = _testDb.NewContext())
            usuarioId = _testDb.AddUsuario(db, "Tomas", _testDb.AddRolSoporte(db, NivelSoporte.Tecnico)).Id;

        using (var s = Nuevo())
            await s.Sut.ActualizarUsuarioAsync(admin, usuarioId, new UpdateUsuarioDto { Nombres = "Tomas", Apellidos = "X", EsActivo = false });

        using var db2 = _testDb.NewContext();
        Assert.Null(await new UsuarioRepository(db2).GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico));
        Assert.False(db2.Usuarios.Find(usuarioId)!.EsActivo);
    }

    [Fact]
    public async Task SlaAndServiceCatalog_CanBeCreatedAndEdited()
    {
        var admin = UnAdmin();
        int responsable;
        using (var db = _testDb.NewContext())
            responsable = _testDb.AddUsuario(db, "Resp").Id;

        SlaDto sla;
        using (var s = Nuevo())
            sla = await s.Sut.GuardarSlaAsync(admin, new SaveSlaDto { Nombre = "Crítico", Descripcion = "d", TiempoRespuestaHoras = 1, TiempoResolucionHoras = 4, PrioridadAplicable = PrioridadTicket.Critica });
        Assert.True(sla.Id > 0);

        ServicioAdminDto servicio;
        using (var s = Nuevo())
            servicio = await s.Sut.GuardarServicioAsync(admin, new SaveServicioDto { Nombre = "VPN", Descripcion = "Acceso remoto", Area = "Redes", ResponsableId = responsable, SlaId = sla.Id });
        Assert.Equal("Crítico", servicio.SlaNombre);
        Assert.StartsWith("Resp", servicio.ResponsableNombre);

        // A second SLA, then move the service to it and retire it.
        SlaDto otro;
        using (var s = Nuevo())
            otro = await s.Sut.GuardarSlaAsync(admin, new SaveSlaDto { Nombre = "Bajo", Descripcion = "d", TiempoRespuestaHoras = 8, TiempoResolucionHoras = 72, PrioridadAplicable = PrioridadTicket.Baja });
        using (var s = Nuevo())
            await s.Sut.GuardarServicioAsync(admin, new SaveServicioDto { Id = servicio.Id, Nombre = "VPN corporativa", Descripcion = "x", Area = "Redes", ResponsableId = responsable, SlaId = otro.Id, EsActivo = false });

        using (var s = Nuevo())
        {
            var lista = (await s.Sut.ListarServiciosAsync(admin)).Single();
            Assert.Equal("VPN corporativa", lista.Nombre);
            Assert.Equal("Bajo", lista.SlaNombre);
            Assert.False(lista.EsActivo);
        }
    }
}
