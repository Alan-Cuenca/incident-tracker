using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using IncidentTracker.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Antivirus;

public sealed class ClamAvOptions
{
    public const string SectionName = "Antivirus";

    /// <summary>Host of a ClamAV daemon (clamd). Empty: files are not scanned.</summary>
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 3310;
    /// <summary>The whole exchange (connect, send, answer) must finish within this time.</summary>
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// Scans a file with a ClamAV daemon over its INSTREAM command: the bytes go to the daemon, never to disk,
/// and nothing is stored if it answers "FOUND" or does not answer at all.
/// </summary>
public sealed class ClamAvAnalizador(IOptions<ClamAvOptions> opciones, ILogger<ClamAvAnalizador> logger) : IAnalizadorDeArchivos
{
    private const int TamanoTrozo = 64 * 1024;

    public async Task<ResultadoAnalisis> AnalizarAsync(string nombreArchivo, byte[] contenido, CancellationToken cancellationToken = default)
    {
        var config = opciones.Value;
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, config.TimeoutSeconds)));

        try
        {
            using var cliente = new TcpClient();
            await cliente.ConnectAsync(config.Host, config.Port, limite.Token);
            await using var red = cliente.GetStream();

            // "z" commands end in a NUL byte. The file follows in chunks, each with its length, and a zero length ends it.
            await red.WriteAsync("zINSTREAM\0"u8.ToArray(), limite.Token);
            var longitud = new byte[4];
            for (var desde = 0; desde < contenido.Length; desde += TamanoTrozo)
            {
                var trozo = Math.Min(TamanoTrozo, contenido.Length - desde);
                BinaryPrimitives.WriteInt32BigEndian(longitud, trozo);
                await red.WriteAsync(longitud, limite.Token);
                await red.WriteAsync(contenido.AsMemory(desde, trozo), limite.Token);
            }
            BinaryPrimitives.WriteInt32BigEndian(longitud, 0);
            await red.WriteAsync(longitud, limite.Token);
            await red.FlushAsync(limite.Token);

            return Interpretar(await LeerRespuestaAsync(red, limite.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Our own time limit, not the caller's cancellation: the daemon is too slow or stuck.
            logger.LogError("ClamAV ({Host}:{Port}) no respondió en {Segundos} s", config.Host, config.Port, config.TimeoutSeconds);
            throw new TimeoutException($"ClamAV did not answer within {config.TimeoutSeconds} s.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "No se pudo analizar el archivo con ClamAV ({Host}:{Port})", config.Host, config.Port);
            throw;
        }
    }

    private static async Task<string> LeerRespuestaAsync(NetworkStream red, CancellationToken ct)
    {
        var buffer = new byte[1024];
        var total = 0;
        while (total < buffer.Length)
        {
            var leidos = await red.ReadAsync(buffer.AsMemory(total), ct);
            if (leidos == 0)
                break;
            total += leidos;
            if (Array.IndexOf(buffer, (byte)0, 0, total) >= 0)
                break;
        }
        return Encoding.UTF8.GetString(buffer, 0, total).TrimEnd('\0', '\n').Trim();
    }

    /// <summary>"stream: OK", "stream: Eicar-Test-Signature FOUND" or "... ERROR".</summary>
    internal static ResultadoAnalisis Interpretar(string respuesta)
    {
        if (respuesta.EndsWith(" OK", StringComparison.Ordinal))
            return ResultadoAnalisis.Limpio;

        if (respuesta.EndsWith(" FOUND", StringComparison.Ordinal))
        {
            var amenaza = respuesta[..^" FOUND".Length];
            var separador = amenaza.IndexOf(": ", StringComparison.Ordinal);
            return new ResultadoAnalisis(separador >= 0 ? amenaza[(separador + 2)..] : amenaza);
        }

        throw new InvalidOperationException($"ClamAV answered: {respuesta}");
    }
}
