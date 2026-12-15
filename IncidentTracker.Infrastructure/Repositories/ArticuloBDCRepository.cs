using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Repositories;

public class ArticuloBDCRepository(ApplicationDbContext db) : IArticuloBDCRepository
{
    private IQueryable<ArticuloBDC> ConAutor() => db.ArticulosBDC.Include(a => a.Autor);

    public Task<ArticuloBDC?> GetByIdAsync(int id) => ConAutor().FirstOrDefaultAsync(a => a.Id == id);

    public async Task<IEnumerable<ArticuloBDC>> GetAllAsync() =>
        await ConAutor().OrderByDescending(a => a.FechaCreacion).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<ArticuloBDC>> GetPublicosAsync() =>
        await ConAutor().Where(a => a.EsPublico).OrderByDescending(a => a.FechaCreacion).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<ArticuloBDC>> BuscarAsync(string termino)
    {
        if (string.IsNullOrWhiteSpace(termino))
            return [];

        // Every word must appear somewhere in the title, keywords or content.
        var query = ConAutor();
        foreach (var palabra in termino.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct())
        {
            var p = palabra;
            query = query.Where(a => a.Titulo.Contains(p) || a.PalabrasClave.Contains(p) || a.Contenido.Contains(p));
        }

        return await query.OrderByDescending(a => a.ContadorUsos).ThenByDescending(a => a.FechaCreacion).AsNoTracking().ToListAsync();
    }

    public async Task<IEnumerable<ArticuloBDC>> GetByCategoriaAsync(string categoria) =>
        await ConAutor().Where(a => a.Categoria == categoria).OrderBy(a => a.Titulo).AsNoTracking().ToListAsync();

    public async Task<IEnumerable<ArticuloBDC>> GetMasUsadosAsync(int cantidad = 10) =>
        await ConAutor().OrderByDescending(a => a.ContadorUsos).Take(cantidad).AsNoTracking().ToListAsync();

    public async Task<ArticuloBDC> CreateAsync(ArticuloBDC articulo)
    {
        db.ArticulosBDC.Add(articulo);
        await db.SaveChangesAsync();
        return articulo;
    }

    public async Task<ArticuloBDC> UpdateAsync(ArticuloBDC articulo)
    {
        if (db.Entry(articulo).State == EntityState.Detached)
            db.Reanexar(articulo);
        articulo.FechaActualizacion = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return articulo;
    }

    public async Task DeleteAsync(int id)
    {
        var articulo = await db.ArticulosBDC.FindAsync(id);
        if (articulo is null) return;
        db.ArticulosBDC.Remove(articulo);
        await db.SaveChangesAsync();
    }

    public Task<bool> ExistsAsync(int id) => db.ArticulosBDC.AnyAsync(a => a.Id == id);

    public async Task<IEnumerable<string>> GetCategoriasAsync() =>
        await db.ArticulosBDC.Select(a => a.Categoria).Distinct().OrderBy(c => c).ToListAsync();

    public async Task<IEnumerable<ArticuloBDC>> GetByTicketAsync(int ticketId) =>
        await ConAutor().Where(a => a.TicketsRelacionados.Any(t => t.Id == ticketId))
            .OrderBy(a => a.Titulo).AsNoTracking().ToListAsync();

    public async Task<bool> VincularATicketAsync(int articuloId, int ticketId)
    {
        var articulo = await db.ArticulosBDC
            .Include(a => a.TicketsRelacionados.Where(t => t.Id == ticketId))
            .FirstOrDefaultAsync(a => a.Id == articuloId);
        if (articulo is null || articulo.TicketsRelacionados.Count > 0)
            return false;

        var ticket = await db.Tickets.FindAsync(ticketId);
        if (ticket is null)
            return false;

        articulo.TicketsRelacionados.Add(ticket);
        articulo.ContadorUsos++;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task DesvincularDeTicketAsync(int articuloId, int ticketId)
    {
        var articulo = await db.ArticulosBDC
            .Include(a => a.TicketsRelacionados.Where(t => t.Id == ticketId))
            .FirstOrDefaultAsync(a => a.Id == articuloId);
        if (articulo is null || articulo.TicketsRelacionados.Count == 0)
            return;

        articulo.TicketsRelacionados.Clear();
        await db.SaveChangesAsync();
    }

    public Task IncrementarContadorUsoAsync(int id) => db.ArticulosBDC
        .Where(a => a.Id == id)
        .ExecuteUpdateAsync(s => s.SetProperty(a => a.ContadorUsos, a => a.ContadorUsos + 1));
}
