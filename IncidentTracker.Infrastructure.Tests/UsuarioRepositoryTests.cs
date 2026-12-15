using IncidentTracker.Infrastructure.Repositories;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class UsuarioRepositoryTests : IDisposable
{
    private readonly TestDb _testDb = new();

    public void Dispose() => _testDb.Dispose();

    [Fact]
    public async Task Siguiente_PicksTheLeastLoadedAgentOfTheTier()
    {
        using var db = _testDb.NewContext();
        var tecnico = _testDb.AddRolSoporte(db, NivelSoporte.Tecnico);
        _testDb.AddUsuario(db, "Carga3", tecnico, carga: 3);
        var libre = _testDb.AddUsuario(db, "Carga1", tecnico, carga: 1);
        _testDb.AddUsuario(db, "Carga2", tecnico, carga: 2);

        var siguiente = await new UsuarioRepository(db).GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico);

        Assert.Equal(libre.Id, siguiente?.Id);
    }

    [Fact]
    public async Task Siguiente_BreaksTiesRoundRobin_NeverAssignedFirst_ThenOldest()
    {
        using var db = _testDb.NewContext();
        var tecnico = _testDb.AddRolSoporte(db, NivelSoporte.Tecnico);
        var ayer = _testDb.AddUsuario(db, "Ayer", tecnico, ultimaAsignacion: DateTime.UtcNow.AddDays(-1));
        var hoy = _testDb.AddUsuario(db, "Hoy", tecnico, ultimaAsignacion: DateTime.UtcNow);
        var repo = new UsuarioRepository(db);

        Assert.Equal(ayer.Id, (await repo.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico))?.Id);

        var nuevo = _testDb.AddUsuario(db, "Nuevo", tecnico);
        Assert.Equal(nuevo.Id, (await repo.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico))?.Id);
        Assert.NotEqual(hoy.Id, nuevo.Id);
    }

    [Fact]
    public async Task Siguiente_IgnoresInactiveUsersInactiveRolesAndOtherTiers()
    {
        using var db = _testDb.NewContext();
        var tecnico = _testDb.AddRolSoporte(db, NivelSoporte.Tecnico);
        var tecnicoInactivo = _testDb.AddRolSoporte(db, NivelSoporte.Tecnico, activo: false);
        var experto = _testDb.AddRolSoporte(db, NivelSoporte.Experto);
        _testDb.AddUsuario(db, "Baja", tecnico, activo: false);
        _testDb.AddUsuario(db, "RolInactivo", tecnicoInactivo);
        _testDb.AddUsuario(db, "Experto", experto);
        _testDb.AddUsuario(db, "SinRol");

        var siguiente = await new UsuarioRepository(db).GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico);

        Assert.Null(siguiente);
    }

    [Fact]
    public async Task ActualizarCarga_IncrementsAndStampsTheLastAssignment()
    {
        using var db = _testDb.NewContext();
        var usuario = _testDb.AddUsuario(db, carga: 2);

        await new UsuarioRepository(db).ActualizarCargaTrabajoAsync(usuario.Id, 1);

        using var otro = _testDb.NewContext();
        var guardado = await otro.Usuarios.FindAsync(usuario.Id);
        Assert.Equal(3, guardado!.CargaTrabajoActual);
        Assert.NotNull(guardado.UltimaAsignacion);
    }

    [Fact]
    public async Task ActualizarCarga_NeverGoesBelowZero_AndKeepsTheLastAssignment()
    {
        using var db = _testDb.NewContext();
        var antes = DateTime.UtcNow.AddHours(-3);
        var usuario = _testDb.AddUsuario(db, carga: 1, ultimaAsignacion: antes);
        var repo = new UsuarioRepository(db);

        await repo.ActualizarCargaTrabajoAsync(usuario.Id, -1);
        await repo.ActualizarCargaTrabajoAsync(usuario.Id, -1);

        using var otro = _testDb.NewContext();
        var guardado = await otro.Usuarios.FindAsync(usuario.Id);
        Assert.Equal(0, guardado!.CargaTrabajoActual);
        Assert.Equal(antes, guardado.UltimaAsignacion);
    }

    [Fact]
    public async Task GetByIdentityUserId_LoadsActiveRoles()
    {
        using var db = _testDb.NewContext();
        var rol = _testDb.AddRolSoporte(db, NivelSoporte.Experto);
        var usuario = _testDb.AddUsuario(db, rol: rol);

        using var otro = _testDb.NewContext();
        var cargado = await new UsuarioRepository(otro).GetByIdentityUserIdAsync(usuario.IdentityUserId);

        Assert.Equal(rol.Nombre, Assert.Single(cargado!.UsuarioRoles).Rol.Nombre);
    }
}
