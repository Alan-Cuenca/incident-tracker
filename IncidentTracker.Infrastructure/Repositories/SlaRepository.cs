using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class SlaRepository(ApplicationDbContext db) : ISlaRepository
{
    public Task<SLA?> GetByIdAsync(int id) => db.SLAs.FirstOrDefaultAsync(s => s.Id == id);

    public async Task<IEnumerable<SLA>> GetAllAsync() =>
        await db.SLAs.OrderBy(s => s.TiempoResolucionHoras).AsNoTracking().ToListAsync();

    public Task<SLA?> GetActivoPorPrioridadAsync(PrioridadTicket prioridad) => db.SLAs
        .Where(s => s.EsActivo && s.PrioridadAplicable == prioridad)
        .OrderBy(s => s.Id)
        .AsNoTracking()
        .FirstOrDefaultAsync();

    public async Task<SLA> CreateAsync(SLA sla)
    {
        db.SLAs.Add(sla);
        await db.SaveChangesAsync();
        return sla;
    }

    public async Task<SLA> UpdateAsync(SLA sla)
    {
        if (db.Entry(sla).State == EntityState.Detached)
            db.Reanexar(sla);
        await db.SaveChangesAsync();
        return sla;
    }
}
