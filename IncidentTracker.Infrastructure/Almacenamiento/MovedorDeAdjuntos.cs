using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IncidentTracker.Infrastructure.Almacenamiento;

/// <summary>
/// Moves the attachments that are still in the database to the external store. Each one is copied first and its
/// row updated after, so stopping half way loses nothing and running it again continues where it stopped.
/// </summary>
public sealed class MovedorDeAdjuntos(ApplicationDbContext db, IAlmacenDeArchivos almacen, ILogger<MovedorDeAdjuntos> logger)
{
    public async Task<int> MoverAsync(CancellationToken cancellationToken = default)
    {
        var pendientes = await db.AdjuntosTicket.AsNoTracking()
            .Where(a => a.ClaveAlmacen == null && a.Tamano > 0)
            .Select(a => a.Id).ToListAsync(cancellationToken);

        var movidos = 0;
        foreach (var id in pendientes)
        {
            var bytes = await db.AdjuntosTicket.AsNoTracking().Where(a => a.Id == id && a.ClaveAlmacen == null)
                .Select(a => a.Contenido).FirstOrDefaultAsync(cancellationToken);
            if (bytes is null)
                continue; // moved or deleted meanwhile

            var clave = AdjuntosEnAlmacen.NuevaClave();
            await almacen.GuardarAsync(clave, bytes, cancellationToken);
            var filas = await db.AdjuntosTicket.Where(a => a.Id == id && a.ClaveAlmacen == null)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.ClaveAlmacen, clave).SetProperty(a => a.Contenido, new byte[0]), cancellationToken);
            if (filas == 0)
                await almacen.BorrarAsync(clave, cancellationToken); // it vanished while copying
            else
                movidos++;
        }

        if (movidos > 0)
            logger.LogInformation("{Cantidad} adjuntos movidos de la base de datos al almacén de archivos", movidos);
        return movidos;
    }
}
