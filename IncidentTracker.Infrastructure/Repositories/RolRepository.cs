using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class RolRepository(ApplicationDbContext db) : IRolRepository
{
    public Task<Rol?> GetByIdAsync(int id) => db.RolesDominio.FirstOrDefaultAsync(r => r.Id == id);

    public async Task<IEnumerable<Rol>> GetAllAsync() =>
        await db.RolesDominio.OrderBy(r => r.Tipo).ThenBy(r => r.NivelSoporte).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Rol>> GetByTipoAsync(TipoRol tipo) =>
        await db.RolesDominio.Where(r => r.Tipo == tipo && r.EsActivo).OrderBy(r => r.Id).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<Rol>> GetByNivelSoporteAsync(NivelSoporte nivel) =>
        await db.RolesDominio.Where(r => r.NivelSoporte == nivel && r.EsActivo).OrderBy(r => r.Id).AsNoTracking().ToListAsync();

    public async Task<Rol> CreateAsync(Rol rol)
    {
        db.RolesDominio.Add(rol);
        await db.SaveChangesAsync();
        return rol;
    }

    public async Task<Rol> UpdateAsync(Rol rol)
    {
        if (db.Entry(rol).State == EntityState.Detached)
            db.Reanexar(rol);
        await db.SaveChangesAsync();
        return rol;
    }

    public async Task DeleteAsync(int id)
    {
        var rol = await db.RolesDominio.FindAsync(id);
        if (rol is null) return;
        db.RolesDominio.Remove(rol);
        await db.SaveChangesAsync();
    }

    public Task<bool> ExistsAsync(int id) => db.RolesDominio.AnyAsync(r => r.Id == id);
}
