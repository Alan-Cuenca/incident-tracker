using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Application.Services;

/// <summary>
/// Where an attachment's bytes go: into its row when no external store is configured, else into the store with the
/// key kept in the row. Shared by the services that create and read attachments.
/// </summary>
public static class AdjuntosEnAlmacen
{
    /// <summary>A new key: by month, so a folder never holds everything, and a random name nobody can guess or climb out of.</summary>
    public static string NuevaClave() => $"{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}";

    /// <summary>Puts the bytes where they belong. Keys written to a store are added to <paramref name="escritos"/> to be undone on failure.</summary>
    internal static async Task GuardarAsync(IAlmacenDeArchivos? almacen, AdjuntoTicket adjunto, byte[] bytes, List<string> escritos)
    {
        if (almacen is null)
        {
            adjunto.Contenido = bytes;
            return;
        }

        var clave = NuevaClave();
        await almacen.GuardarAsync(clave, bytes);
        escritos.Add(clave);
        adjunto.ClaveAlmacen = clave;
        adjunto.Contenido = [];
    }

    /// <summary>The bytes of a stored attachment; null if its file is gone from the store.</summary>
    internal static async Task<byte[]?> LeerAsync(IAlmacenDeArchivos? almacen, AdjuntoTicket adjunto)
    {
        if (adjunto.ClaveAlmacen is null)
            return adjunto.Contenido;

        // Files were moved out of the database, so reading them needs the store they went to.
        if (almacen is null)
            throw new InvalidOperationException("Attachments are in an external store but Storage:Provider is not configured.");
        return await almacen.LeerAsync(adjunto.ClaveAlmacen);
    }

    /// <summary>Undoes writes whose row never made it to the database.</summary>
    internal static async Task DeshacerAsync(IAlmacenDeArchivos? almacen, List<string> escritos)
    {
        if (almacen is null)
            return;
        foreach (var clave in escritos)
            await almacen.BorrarAsync(clave);
        escritos.Clear();
    }
}
