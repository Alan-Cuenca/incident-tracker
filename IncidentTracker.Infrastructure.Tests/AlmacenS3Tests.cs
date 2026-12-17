using System.Net;
using System.Text;
using Amazon.S3;
using IncidentTracker.Application.Services;
using IncidentTracker.Infrastructure.Almacenamiento;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Tests;

/// <summary>The S3 store, with the real AWS client talking over HTTP to a stand-in for the service (path-style, signed).</summary>
public sealed class AlmacenS3Tests : IDisposable
{
    /// <summary>Keeps objects in a dictionary and speaks just enough of the S3 API: PUT, GET and DELETE of one object.</summary>
    private sealed class FalsoS3 : IDisposable
    {
        private readonly HttpListener _escucha = new();
        public Dictionary<string, byte[]> Objetos { get; } = new();
        public List<string> Peticiones { get; } = new();
        public bool NegarBorrado { get; set; }
        public bool NegarEscritura { get; set; }
        public string Url { get; }

        public FalsoS3()
        {
            var puerto = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            puerto.Start();
            var n = ((IPEndPoint)puerto.LocalEndpoint).Port;
            puerto.Stop();
            Url = $"http://127.0.0.1:{n}";
            _escucha.Prefixes.Add(Url + "/");
            _escucha.Start();
            _ = Task.Run(Atender);
        }

        private async Task Atender()
        {
            while (_escucha.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _escucha.GetContextAsync(); }
                catch { return; }
                try { await Responder(ctx); }
                catch { ctx.Response.Abort(); }
            }
        }

        private async Task Responder(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            var clave = Uri.UnescapeDataString(req.Url!.AbsolutePath.TrimStart('/')); // bucket/key
            lock (Peticiones) Peticiones.Add($"{req.HttpMethod} {clave}");

            if (req.Headers["Authorization"] is not { } auth || !auth.StartsWith("AWS4-HMAC-SHA256"))
            {
                await Error(res, 403, "AccessDenied");
                return;
            }

            switch (req.HttpMethod)
            {
                case "PUT":
                    if (NegarEscritura) { await Error(res, 403, "AccessDenied"); return; }
                    var recibido = await LeerCuerpo(req);
                    lock (Objetos) Objetos[clave] = recibido;
                    res.Headers["ETag"] = "\"fake\"";
                    res.StatusCode = 200;
                    break;
                case "GET":
                    byte[]? datos;
                    lock (Objetos) Objetos.TryGetValue(clave, out datos);
                    if (datos is null) { await Error(res, 404, "NoSuchKey"); return; }
                    res.StatusCode = 200;
                    res.ContentLength64 = datos.Length;
                    await res.OutputStream.WriteAsync(datos);
                    break;
                case "DELETE":
                    if (NegarBorrado) { await Error(res, 403, "AccessDenied"); return; }
                    lock (Objetos) Objetos.Remove(clave);
                    res.StatusCode = 204;
                    break;
                default:
                    await Error(res, 405, "MethodNotAllowed");
                    return;
            }
            res.Close();
        }

        /// <summary>The SDK may send the body in "aws-chunked" pieces (size;signature, data, CRLF ... 0).</summary>
        private static async Task<byte[]> LeerCuerpo(HttpListenerRequest req)
        {
            using var todo = new MemoryStream();
            await req.InputStream.CopyToAsync(todo);
            var bytes = todo.ToArray();
            var troceado = (req.Headers["x-amz-content-sha256"] ?? "").StartsWith("STREAMING-")
                           || (req.Headers["Content-Encoding"] ?? "").Contains("aws-chunked");
            if (!troceado)
                return bytes;

            var salida = new MemoryStream();
            var i = 0;
            while (i < bytes.Length)
            {
                var fin = Array.IndexOf(bytes, (byte)'\r', i);
                var cabecera = Encoding.ASCII.GetString(bytes, i, fin - i);
                var tamano = Convert.ToInt32(cabecera.Split(';')[0], 16);
                i = fin + 2;
                if (tamano == 0)
                    break;
                salida.Write(bytes, i, tamano);
                i += tamano + 2;
            }
            return salida.ToArray();
        }

        private static async Task Error(HttpListenerResponse res, int estado, string codigo)
        {
            var cuerpo = Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Error><Code>{codigo}</Code><Message>{codigo}</Message></Error>");
            res.StatusCode = estado;
            res.ContentType = "application/xml";
            res.ContentLength64 = cuerpo.Length;
            await res.OutputStream.WriteAsync(cuerpo);
            res.Close();
        }

        public void Dispose() => _escucha.Close();
    }

    private readonly FalsoS3 _s3 = new();

    public void Dispose() => _s3.Dispose();

    private AlmacenS3 Almacen(string prefijo = "", string bucket = "adjuntos", string? clave = "AKIATEST")
    {
        var opciones = new AlmacenOptions
        {
            Provider = "S3",
            S3 = new S3Options { Bucket = bucket, Prefix = prefijo, Endpoint = _s3.Url, AccessKey = clave ?? "", SecretKey = clave is null ? "" : "secreto-de-prueba" }
        };
        return new AlmacenS3(AlmacenS3.CrearCliente(opciones.S3), Options.Create(opciones), NullLogger<AlmacenS3>.Instance);
    }

    [Fact]
    public async Task AFileIsWrittenAsAnObject_ReadBack_AndDeleted()
    {
        var almacen = Almacen();
        var clave = AdjuntosEnAlmacen.NuevaClave();
        var contenido = new byte[200_000];
        new Random(7).NextBytes(contenido);

        await almacen.GuardarAsync(clave, contenido);

        Assert.Equal(contenido, _s3.Objetos[$"adjuntos/{clave}"]);
        Assert.Equal(contenido, await almacen.LeerAsync(clave));

        await almacen.BorrarAsync(clave);
        Assert.Empty(_s3.Objetos);
        Assert.Null(await almacen.LeerAsync(clave));
        await almacen.BorrarAsync(clave); // already gone: no error
    }

    [Fact]
    public async Task AnEmptyFileIsStoredToo()
    {
        var almacen = Almacen();
        var clave = AdjuntosEnAlmacen.NuevaClave();

        await almacen.GuardarAsync(clave, []);

        Assert.Empty((await almacen.LeerAsync(clave))!);
    }

    [Fact]
    public async Task ThePrefixKeepsTheFilesInsideTheirFolderOfTheBucket()
    {
        var almacen = Almacen(prefijo: "/incident-tracker/prod/");
        var clave = AdjuntosEnAlmacen.NuevaClave();

        await almacen.GuardarAsync(clave, [1, 2, 3]);

        Assert.Equal([1, 2, 3], _s3.Objetos[$"adjuntos/incident-tracker/prod/{clave}"]);
        Assert.Equal([1, 2, 3], await almacen.LeerAsync(clave));
    }

    [Fact]
    public async Task EveryRequestIsSigned()
    {
        // The stand-in refuses anything without an AWS signature, so a missing one would show up as a failure here.
        var almacen = Almacen();
        await almacen.GuardarAsync(AdjuntosEnAlmacen.NuevaClave(), [1]);
        Assert.Single(_s3.Objetos);
    }

    [Fact]
    public async Task IfTheServiceRefusesTheWrite_ItThrows_SoNoRowIsSaved()
    {
        _s3.NegarEscritura = true;

        await Assert.ThrowsAsync<AmazonS3Exception>(() => Almacen().GuardarAsync(AdjuntosEnAlmacen.NuevaClave(), [1]));
    }

    [Fact]
    public async Task IfTheServiceRefusesTheDelete_ItIsOnlyLogged_BecauseTheRowIsAlreadyGone()
    {
        var almacen = Almacen();
        var clave = AdjuntosEnAlmacen.NuevaClave();
        await almacen.GuardarAsync(clave, [1]);
        _s3.NegarBorrado = true;

        await almacen.BorrarAsync(clave); // does not throw

        Assert.Single(_s3.Objetos);
    }

    [Fact]
    public async Task VerifyingLeavesNothingBehind_AndFailsWhenTheBucketCannotBeWritten()
    {
        var almacen = Almacen();
        await almacen.VerificarAsync();
        Assert.Empty(_s3.Objetos);
        Assert.Contains(_s3.Peticiones, p => p.StartsWith("DELETE adjuntos/.verificacion-"));

        _s3.NegarEscritura = true;
        await Assert.ThrowsAsync<AmazonS3Exception>(() => almacen.VerificarAsync());
    }

    [Fact]
    public void ItNeedsABucket()
    {
        Assert.Throws<InvalidOperationException>(() => Almacen(bucket: " "));
    }
}
