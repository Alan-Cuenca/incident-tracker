using System.Text.RegularExpressions;
using IncidentTracker.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Almacenamiento;

public sealed class AlmacenOptions
{
    public const string SectionName = "Storage";

    /// <summary>"Database" (default): the bytes stay in the row. "Folder": they go to <see cref="Path"/>. "S3": to a bucket.</summary>
    public string Provider { get; set; } = "Database";
    /// <summary>Folder for the files (a volume or a share). It must be writable by the app and backed up with the database.</summary>
    public string Path { get; set; } = string.Empty;
    /// <summary>On startup, move the files still in the database to the store (safe to leave on: it only moves what is left).</summary>
    public bool MoveExistingOnStartup { get; set; }
    /// <summary>Settings of the "S3" provider.</summary>
    public S3Options S3 { get; set; } = new();
}

/// <summary>An S3 bucket: AWS or anything that speaks its API (MinIO, Cloudflare R2, Backblaze B2, Ceph...).</summary>
public sealed class S3Options
{
    public string Bucket { get; set; } = string.Empty;
    /// <summary>Folder-like prefix inside the bucket, to share it with other things. Empty: the root.</summary>
    public string Prefix { get; set; } = string.Empty;
    /// <summary>AWS region, e.g. eu-west-1. Most other services accept the default.</summary>
    public string Region { get; set; } = "us-east-1";
    /// <summary>Address of an S3-compatible service (https://minio.example.com). Empty: AWS itself.</summary>
    public string Endpoint { get; set; } = string.Empty;
    /// <summary>Bucket in the path (host/bucket) instead of the host name (bucket.host). Needed by most self-hosted services.</summary>
    public bool? ForcePathStyle { get; set; }
    /// <summary>Empty: the usual AWS sources (environment, shared profile, instance or task role).</summary>
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}

/// <summary>Files in a folder, one per key: year/month/name. Nothing outside the folder can be reached through a key.</summary>
public sealed partial class AlmacenEnCarpeta : IAlmacenDeArchivos
{
    private readonly string _raiz;
    private readonly ILogger<AlmacenEnCarpeta> _logger;

    public AlmacenEnCarpeta(IOptions<AlmacenOptions> opciones, ILogger<AlmacenEnCarpeta> logger)
    {
        var ruta = opciones.Value.Path;
        if (string.IsNullOrWhiteSpace(ruta))
            throw new InvalidOperationException("Storage:Path is required when Storage:Provider is Folder.");

        _raiz = System.IO.Path.GetFullPath(ruta);
        _logger = logger;
        // Failing here, at startup, beats failing at the first upload.
        Directory.CreateDirectory(_raiz);
        var prueba = System.IO.Path.Combine(_raiz, $".escritura-{Guid.NewGuid():N}");
        File.WriteAllBytes(prueba, []);
        File.Delete(prueba);
    }

    [GeneratedRegex(@"^\d{4}/\d{2}/[0-9a-f]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoDeClave();

    public async Task GuardarAsync(string clave, byte[] contenido, CancellationToken cancellationToken = default)
    {
        var ruta = Ruta(clave);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ruta)!);

        // Written aside and renamed, so a file is either whole or not there: never half written.
        var temporal = ruta + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporal, contenido, cancellationToken);
            File.Move(temporal, ruta, overwrite: false);
        }
        catch
        {
            TryDelete(temporal);
            throw;
        }
    }

    public async Task<byte[]?> LeerAsync(string clave, CancellationToken cancellationToken = default)
    {
        try
        {
            return await File.ReadAllBytesAsync(Ruta(clave), cancellationToken);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            _logger.LogError("No existe el archivo {Clave} en {Raiz}: ¿se restauró la base de datos sin la carpeta?", clave, _raiz);
            return null;
        }
    }

    public Task BorrarAsync(string clave, CancellationToken cancellationToken = default)
    {
        TryDelete(Ruta(clave));
        return Task.CompletedTask;
    }

    private void TryDelete(string ruta)
    {
        try
        {
            File.Delete(ruta); // no error if it is not there
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "No se pudo borrar {Ruta}; queda un archivo sin dueño", ruta);
        }
    }

    private string Ruta(string clave)
    {
        if (!FormatoDeClave().IsMatch(clave))
            throw new ArgumentException("Not a key made by this application.", nameof(clave));

        var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(_raiz, clave));
        if (!ruta.StartsWith(_raiz + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("The key leaves the store.", nameof(clave));
        return ruta;
    }
}
