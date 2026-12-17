using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using IncidentTracker.Infrastructure.Antivirus;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Tests;

/// <summary>The ClamAV client against a stand-in for the daemon that speaks the same INSTREAM protocol.</summary>
public class ClamAvAnalizadorTests
{
    private sealed class FalsoClamd : IDisposable
    {
        private readonly TcpListener _escucha = new(IPAddress.Loopback, 0);
        public int Puerto => ((IPEndPoint)_escucha.LocalEndpoint).Port;
        public string? Orden { get; private set; }
        public byte[]? Recibido { get; private set; }
        public List<int> Trozos { get; } = [];
        public Task Atencion { get; private set; } = Task.CompletedTask;

        public FalsoClamd(string? respuesta, bool noResponder = false)
        {
            _escucha.Start();
            Atencion = Task.Run(async () =>
            {
                using var cliente = await _escucha.AcceptTcpClientAsync();
                await using var red = cliente.GetStream();
                var orden = new byte[10];
                await red.ReadExactlyAsync(orden);
                Orden = Encoding.ASCII.GetString(orden);

                using var memoria = new MemoryStream();
                var longitud = new byte[4];
                while (true)
                {
                    await red.ReadExactlyAsync(longitud);
                    var n = BinaryPrimitives.ReadInt32BigEndian(longitud);
                    if (n == 0)
                        break;
                    Trozos.Add(n);
                    var trozo = new byte[n];
                    await red.ReadExactlyAsync(trozo);
                    memoria.Write(trozo);
                }
                Recibido = memoria.ToArray();

                if (noResponder)
                {
                    await Task.Delay(TimeSpan.FromSeconds(10));
                    return;
                }
                await red.WriteAsync(Encoding.ASCII.GetBytes(respuesta + "\0"));
            });
        }

        public void Dispose() => _escucha.Stop();
    }

    private static ClamAvAnalizador Analizador(int puerto, int segundos = 10) =>
        new(Options.Create(new ClamAvOptions { Host = "127.0.0.1", Port = puerto, TimeoutSeconds = segundos }), NullLogger<ClamAvAnalizador>.Instance);

    [Fact]
    public async Task ACleanFile_IsSentInChunksAfterTheInstreamCommand_AndComesBackClean()
    {
        using var clamd = new FalsoClamd("stream: OK");
        var contenido = new byte[150_000];
        new Random(1).NextBytes(contenido);

        var resultado = await Analizador(clamd.Puerto).AnalizarAsync("a.txt", contenido);
        await clamd.Atencion;

        Assert.False(resultado.Infectado);
        Assert.Equal("zINSTREAM\0", clamd.Orden);
        Assert.Equal(contenido, clamd.Recibido);
        Assert.Equal([65536, 65536, 18928], clamd.Trozos);
    }

    [Fact]
    public async Task AnInfectedFile_ComesBackWithTheNameOfTheThreat()
    {
        using var clamd = new FalsoClamd("stream: Eicar-Test-Signature FOUND");

        var resultado = await Analizador(clamd.Puerto).AnalizarAsync("a.txt", [65]);

        Assert.True(resultado.Infectado);
        Assert.Equal("Eicar-Test-Signature", resultado.Amenaza);
    }

    [Fact]
    public async Task AnEmptyFile_StillCompletesTheExchange()
    {
        using var clamd = new FalsoClamd("stream: OK");

        var resultado = await Analizador(clamd.Puerto).AnalizarAsync("a.txt", []);

        Assert.False(resultado.Infectado);
        Assert.Empty(clamd.Recibido!);
    }

    [Fact]
    public async Task AnErrorFromTheDaemon_IsNotTakenAsClean()
    {
        using var clamd = new FalsoClamd("INSTREAM size limit exceeded. ERROR");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Analizador(clamd.Puerto).AnalizarAsync("a.txt", [65]));
    }

    [Fact]
    public async Task WithNoDaemonListening_ItThrows_SoTheFileIsRefused()
    {
        var libre = new TcpListener(IPAddress.Loopback, 0);
        libre.Start();
        var puerto = ((IPEndPoint)libre.LocalEndpoint).Port;
        libre.Stop(); // nobody listens there now

        await Assert.ThrowsAnyAsync<Exception>(() => Analizador(puerto).AnalizarAsync("a.txt", [65]));
    }

    [Fact]
    public async Task ADaemonThatNeverAnswers_TimesOutInsteadOfHangingTheUpload()
    {
        using var clamd = new FalsoClamd(null, noResponder: true);

        await Assert.ThrowsAsync<TimeoutException>(() => Analizador(clamd.Puerto, segundos: 1).AnalizarAsync("a.txt", [65]));
    }

    [Theory]
    [InlineData("stream: OK", null)]
    [InlineData("stream: Win.Test.EICAR_HDB-1 FOUND", "Win.Test.EICAR_HDB-1")]
    public void TheAnswersOfTheDaemonAreRead(string respuesta, string? amenaza) =>
        Assert.Equal(amenaza, ClamAvAnalizador.Interpretar(respuesta).Amenaza);
}
