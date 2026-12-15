using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class UsuarioRepository(ApplicationDbContext db) : IUsuarioRepository
{
    private IQueryable<Usuario> ConRoles() => db.Usuarios
        .Include(u => u.UsuarioRoles.Where(ur => ur.EsActivo)).ThenInclude(ur => ur.Rol);

    public Task<Usuario?> GetByIdAsync(int id) => ConRoles().FirstOrDefaultAsync(u => u.Id == id);

    public Task<Usuario?> GetByIdentityUserIdAsync(string identityUserId) =>
        ConRoles().FirstOrDefaultAsync(u => u.IdentityUserId == identityUserId);

    public Task<Usuario?> GetByEmailAsync(string email) =>
        ConRoles().FirstOrDefaultAsync(u => u.Email == email);

    public async Task<IEnumerable<Usuario>> GetAllAsync() =>
        await ConRoles().OrderBy(u => u.Apellidos).ThenBy(u => u.Nombres).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Usuario>> GetByRolAsync(int rolId) =>
        await ConRoles()
            .Where(u => u.UsuarioRoles.Any(ur => ur.RolId == rolId && ur.EsActivo))
            .OrderBy(u => u.Apellidos).ThenBy(u => u.Nombres)
            .AsNoTracking().ToListAsync();

    /// <summary>Active support agents of one tier, least loaded first, then the one waiting longest.</summary>
    private IQueryable<Usuario> AgentesDelNivel(NivelSoporte nivel) => ConRoles()
        .Where(u => u.EsActivo && u.UsuarioRoles.Any(ur =>
            ur.EsActivo && ur.Rol.EsActivo &&
            ur.Rol.Tipo == TipoRol.SoporteTecnico && ur.Rol.NivelSoporte == nivel))
        .OrderBy(u => u.CargaTrabajoActual)
        .ThenBy(u => u.UltimaAsignacion == null ? 0 : 1) // never assigned first
        .ThenBy(u => u.UltimaAsignacion)
        .ThenBy(u => u.Id);

    public async Task<IEnumerable<Usuario>> GetSoporteTecnicoDisponibleAsync(NivelSoporte nivel) =>
        await AgentesDelNivel(nivel).AsNoTracking().ToListAsync();

    public Task<Usuario?> GetSiguienteParaAsignacionAsync(NivelSoporte nivel) =>
        AgentesDelNivel(nivel).AsNoTracking().FirstOrDefaultAsync();

    public async Task<Usuario> CreateAsync(Usuario usuario)
    {
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    public async Task<Usuario> UpdateAsync(Usuario usuario)
    {
        if (db.Entry(usuario).State == EntityState.Detached)
            db.Reanexar(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    public async Task DeleteAsync(int id)
    {
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null) return;
        db.Usuarios.Remove(usuario);
        await db.SaveChangesAsync();
    }

    public async Task ReemplazarRolesAsync(int usuarioId, IReadOnlyCollection<int> rolIds)
    {
        var actuales = await db.UsuarioRoles.Where(ur => ur.UsuarioId == usuarioId).ToListAsync();

        db.UsuarioRoles.RemoveRange(actuales.Where(ur => !rolIds.Contains(ur.RolId)));
        foreach (var existente in actuales.Where(ur => rolIds.Contains(ur.RolId) && !ur.EsActivo))
            existente.EsActivo = true;
        foreach (var rolId in rolIds.Except(actuales.Select(ur => ur.RolId)))
            db.UsuarioRoles.Add(new UsuarioRol { UsuarioId = usuarioId, RolId = rolId });

        await db.SaveChangesAsync();
    }

    public Task<bool> ExistsAsync(int id) => db.Usuarios.AnyAsync(u => u.Id == id);

    /// <summary>
    /// Atomic in the database (no read-modify-write), so two simultaneous assignments cannot lose an update.
    /// A positive delta also stamps UltimaAsignacion for the round-robin tie-break.
    /// </summary>
    public async Task ActualizarCargaTrabajoAsync(int usuarioId, int delta)
    {
        var ahora = DateTime.UtcNow;
        var query = db.Usuarios.Where(u => u.Id == usuarioId);

        if (delta > 0)
        {
            await query.ExecuteUpdateAsync(s => s
                .SetProperty(u => u.CargaTrabajoActual, u => u.CargaTrabajoActual + delta)
                .SetProperty(u => u.UltimaAsignacion, ahora));
        }
        else
        {
            // Never below zero.
            await query.ExecuteUpdateAsync(s => s
                .SetProperty(u => u.CargaTrabajoActual,
                    u => u.CargaTrabajoActual + delta < 0 ? 0 : u.CargaTrabajoActual + delta));
        }
    }
}
