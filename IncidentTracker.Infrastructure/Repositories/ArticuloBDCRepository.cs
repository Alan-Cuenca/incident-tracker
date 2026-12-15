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

    public async Task<int?> GetCalificacionAsync(int articuloId, int usuarioId) =>
        await db.CalificacionesArticulo
            .Where(c => c.ArticuloId == articuloId && c.UsuarioId == usuarioId)
            .Select(c => (int?)c.Valor)
            .FirstOrDefaultAsync();

    public async Task CalificarAsync(int articuloId, int usuarioId, int valor)
    {
        var existente = await db.CalificacionesArticulo
            .FirstOrDefaultAsync(c => c.ArticuloId == articuloId && c.UsuarioId == usuarioId);
        if (existente is null)
            db.CalificacionesArticulo.Add(new CalificacionArticulo { ArticuloId = articuloId, UsuarioId = usuarioId, Valor = valor });
        else
        {
            existente.Valor = valor;
            existente.Fecha = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();

        // Keep the article's summary in step (the list screens read it without joining the ratings).
        var notas = await db.CalificacionesArticulo.Where(c => c.ArticuloId == articuloId).Select(c => c.Valor).ToListAsync();
        var promedio = notas.Count == 0 ? 0 : Math.Round(notas.Average(), 2);
        // Through the tracked entity (not a bulk update), so the copy this context already holds is current too.
        var articulo = await db.ArticulosBDC.FindAsync(articuloId);
        if (articulo is null) return;
        articulo.CalificacionPromedio = promedio;
        articulo.NumeroCalificaciones = notas.Count;
        await db.SaveChangesAsync();
    }

    public Task IncrementarContadorUsoAsync(int id) => db.ArticulosBDC
        .Where(a => a.Id == id)
        .ExecuteUpdateAsync(s => s.SetProperty(a => a.ContadorUsos, a => a.ContadorUsos + 1));
}
