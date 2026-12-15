using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class CatalogoServicioRepository(ApplicationDbContext db) : ICatalogoServicioRepository
{
    private IQueryable<CatalogoServicio> ConSla() => db.CatalogosServicio.Include(c => c.SLA).Include(c => c.Responsable);

    public Task<CatalogoServicio?> GetByIdAsync(int id) => ConSla().FirstOrDefaultAsync(c => c.Id == id);

    public async Task<IEnumerable<CatalogoServicio>> GetAllAsync() =>
        await ConSla().OrderBy(c => c.Area).ThenBy(c => c.Nombre).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<CatalogoServicio>> GetByAreaAsync(string area) =>
        await ConSla().Where(c => c.Area == area).OrderBy(c => c.Nombre).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<CatalogoServicio>> GetActivosAsync() =>
        await ConSla().Where(c => c.EsActivo).OrderBy(c => c.Area).ThenBy(c => c.Nombre).AsNoTracking().ToListAsync();

    public async Task<CatalogoServicio> CreateAsync(CatalogoServicio catalogo)
    {
        db.CatalogosServicio.Add(catalogo);
        await db.SaveChangesAsync();
        return catalogo;
    }

    public async Task<CatalogoServicio> UpdateAsync(CatalogoServicio catalogo)
    {
        if (db.Entry(catalogo).State == EntityState.Detached)
            db.Reanexar(catalogo);
        await db.SaveChangesAsync();
        return catalogo;
    }

    public async Task DeleteAsync(int id)
    {
        var catalogo = await db.CatalogosServicio.FindAsync(id);
        if (catalogo is null) return;
        db.CatalogosServicio.Remove(catalogo);
        await db.SaveChangesAsync();
    }

    public Task<bool> ExistsAsync(int id) => db.CatalogosServicio.AnyAsync(c => c.Id == id);
}
