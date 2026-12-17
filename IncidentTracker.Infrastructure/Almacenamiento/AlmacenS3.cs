using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using IncidentTracker.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Almacenamiento;

/// <summary>Files as objects of an S3 bucket, one per key. The bucket stays private: files only leave through the app.</summary>
public sealed class AlmacenS3 : IAlmacenDeArchivos, IAlmacenVerificable
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucket;
    private readonly string _prefijo;
    private readonly ILogger<AlmacenS3> _logger;

    public AlmacenS3(IAmazonS3 s3, IOptions<AlmacenOptions> opciones, ILogger<AlmacenS3> logger)
    {
        var config = opciones.Value.S3;
        if (string.IsNullOrWhiteSpace(config.Bucket))
            throw new InvalidOperationException("Storage:S3:Bucket is required when Storage:Provider is S3.");

        _s3 = s3;
        _bucket = config.Bucket.Trim();
        var prefijo = config.Prefix.Trim().Trim('/');
        _prefijo = prefijo.Length == 0 ? "" : prefijo + "/";
        _logger = logger;
    }

    /// <summary>Builds the client from the settings: AWS by default, or the given endpoint.</summary>
    public static IAmazonS3 CrearCliente(S3Options config)
    {
        var s3 = new AmazonS3Config
        {
            // Many S3-compatible services do not know the checksums newer SDKs send by default.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        if (string.IsNullOrWhiteSpace(config.Endpoint))
        {
            s3.RegionEndpoint = RegionEndpoint.GetBySystemName(config.Region);
        }
        else
        {
            s3.ServiceURL = config.Endpoint.Trim();
            s3.AuthenticationRegion = config.Region;
            s3.ForcePathStyle = config.ForcePathStyle ?? true;
        }
        if (config.ForcePathStyle is { } estilo)
            s3.ForcePathStyle = estilo;

        return string.IsNullOrWhiteSpace(config.AccessKey)
            ? new AmazonS3Client(s3)
            : new AmazonS3Client(new BasicAWSCredentials(config.AccessKey, config.SecretKey), s3);
    }

    public async Task GuardarAsync(string clave, byte[] contenido, CancellationToken cancellationToken = default)
    {
        using var datos = new MemoryStream(contenido, writable: false);
        await _s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket,
            Key = _prefijo + clave,
            InputStream = datos,
            ContentType = "application/octet-stream" // never what the browser claimed: the app decides how it is served
        }, cancellationToken);
    }

    public async Task<byte[]?> LeerAsync(string clave, CancellationToken cancellationToken = default)
    {
        try
        {
            using var respuesta = await _s3.GetObjectAsync(_bucket, _prefijo + clave, cancellationToken);
            using var memoria = new MemoryStream();
            await respuesta.ResponseStream.CopyToAsync(memoria, cancellationToken);
            return memoria.ToArray();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.ErrorCode == "NoSuchKey")
        {
            _logger.LogError("No existe el objeto {Clave} en el bucket {Bucket}: ¿se restauró la base de datos sin el bucket?", clave, _bucket);
            return null;
        }
    }

    public async Task BorrarAsync(string clave, CancellationToken cancellationToken = default)
    {
        try
        {
            await _s3.DeleteObjectAsync(_bucket, _prefijo + clave, cancellationToken); // no error if it is not there
        }
        catch (Exception ex) when (ex is AmazonServiceException or HttpRequestException or IOException)
        {
            _logger.LogWarning(ex, "No se pudo borrar {Clave} del bucket {Bucket}; queda un objeto sin dueño", clave, _bucket);
        }
    }

    public async Task VerificarAsync(CancellationToken cancellationToken = default)
    {
        var prueba = $"{_prefijo}.verificacion-{Guid.NewGuid():N}";
        await _s3.PutObjectAsync(new PutObjectRequest { BucketName = _bucket, Key = prueba, ContentBody = "ok" }, cancellationToken);
        await _s3.DeleteObjectAsync(_bucket, prueba, cancellationToken);
    }
}
