namespace IncidentTracker.Application.Interfaces;

/// <summary>
/// Where the bytes of attachments live when they are not in the database. Registered only when an external store is
/// configured (Storage:Provider); without one every file stays in its row, as it always did.
/// </summary>
public interface IAlmacenDeArchivos
{
    /// <summary>Writes the file under the key. A key is never reused, so there is nothing to overwrite.</summary>
    Task GuardarAsync(string clave, byte[] contenido, CancellationToken cancellationToken = default);

    /// <summary>The bytes, or null if there is no such file.</summary>
    Task<byte[]?> LeerAsync(string clave, CancellationToken cancellationToken = default);

    /// <summary>Removes the file. Not finding it is fine; other failures are logged, not thrown: the row is already gone.</summary>
    Task BorrarAsync(string clave, CancellationToken cancellationToken = default);
}
