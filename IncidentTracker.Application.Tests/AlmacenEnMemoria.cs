using IncidentTracker.Application.Interfaces;

namespace IncidentTracker.Application.Tests;

/// <summary>An external file store that keeps the files in a dictionary.</summary>
public sealed class AlmacenEnMemoria : IAlmacenDeArchivos
{
    public Dictionary<string, byte[]> Archivos { get; } = new();

    public Task GuardarAsync(string clave, byte[] contenido, CancellationToken cancellationToken = default)
    {
        Archivos.Add(clave, contenido);
        return Task.CompletedTask;
    }

    public Task<byte[]?> LeerAsync(string clave, CancellationToken cancellationToken = default) =>
        Task.FromResult(Archivos.TryGetValue(clave, out var bytes) ? bytes : null);

    public Task BorrarAsync(string clave, CancellationToken cancellationToken = default)
    {
        Archivos.Remove(clave);
        return Task.CompletedTask;
    }
}
