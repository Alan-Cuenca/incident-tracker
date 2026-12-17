namespace IncidentTracker.Application.Interfaces;

/// <summary>
/// Looks for malware in a file before it is stored. Registered only when a scanner is configured; without one,
/// files are stored after the checks of type, size and content signature.
/// </summary>
public interface IAnalizadorDeArchivos
{
    /// <summary>Throws when the scanner cannot be reached: the file is then refused, never stored unchecked.</summary>
    Task<ResultadoAnalisis> AnalizarAsync(string nombreArchivo, byte[] contenido, CancellationToken cancellationToken = default);
}

/// <summary>What the scanner found: the name of the threat, or nothing.</summary>
public sealed record ResultadoAnalisis(string? Amenaza)
{
    public bool Infectado => Amenaza is not null;
    public static ResultadoAnalisis Limpio { get; } = new((string?)null);
}
