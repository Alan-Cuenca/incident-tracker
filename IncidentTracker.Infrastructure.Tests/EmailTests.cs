using System.Net;
using System.Net.Sockets;
using System.Text;
using IncidentTracker.Infrastructure.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Tests;

public class EmailTests
{
    private static SmtpOptions Habilitado(int puerto = 2525) => new()
    {
        Host = "localhost", Port = puerto, Security = SmtpSecurity.None, FromAddress = "soporte@test.local", FromName = "Soporte"
    };

    private static EmailQueue Cola(SmtpOptions options) => new(Options.Create(options), NullLogger<EmailQueue>.Instance);

    // ---------- Cola ----------

    [Fact]
    public async Task Queue_DoesNothing_WhenEmailIsNotConfigured()
    {
        var cola = Cola(new SmtpOptions());

        await cola.EncolarAsync("ana@test.local", "Hola", "<p>x</p>");

        Assert.False(cola.Habilitado);
        Assert.False(cola.EnviarNotificaciones);
        Assert.False(cola.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Queue_KeepsValidMessages_AndDropsMalformedAddresses()
    {
        var cola = Cola(Habilitado());

        await cola.EncolarAsync("no es un correo", "Mal", "<p>x</p>");
        await cola.EncolarAsync("ana@test.local", "Bien", "<p>x</p>");

        Assert.True(cola.Reader.TryRead(out var mensaje));
        Assert.Equal("Bien", mensaje!.Subject);
        Assert.False(cola.Reader.TryRead(out _));
    }

    [Fact]
    public void Queue_ExposesTheNotificationSwitchAndTheBaseUrl()
    {
        var options = Habilitado();
        options.AppUrl = "https://soporte.test/";
        options.SendNotifications = false;
        var cola = Cola(options);

        Assert.True(cola.Habilitado);
        Assert.False(cola.EnviarNotificaciones);
        Assert.Equal("https://soporte.test", cola.UrlBase);
    }

    // ---------- Mensaje ----------

    [Fact]
    public void Build_SetsSenderRecipientAndHtml_AndKeepsTheSubjectOnOneLine()
    {
        var mime = SmtpEmailTransport.Build(new EmailMessage("ana@test.local", "Línea 1\r\nBcc: x@evil.test", "<p>Hola</p>"), Habilitado());

        Assert.Equal("soporte@test.local", mime.From.Mailboxes.Single().Address);
        Assert.Equal("Soporte", mime.From.Mailboxes.Single().Name);
        Assert.Equal("ana@test.local", mime.To.Mailboxes.Single().Address);
        Assert.DoesNotContain('\n', mime.Subject!);
        Assert.Empty(mime.Bcc);
        Assert.Contains("<p>Hola</p>", mime.HtmlBody);
    }

    // ---------- Entrega real contra un servidor SMTP de prueba ----------

    [Fact]
    public async Task Transport_DeliversTheMessageOverSmtp()
    {
        using var servidor = new SmtpDePrueba();
        var transporte = new SmtpEmailTransport(Options.Create(Habilitado(servidor.Puerto)));

        await transporte.SendAsync(new EmailMessage("ana@test.local", "Ticket #7 asignado", "<p>Hola Ana</p>"));

        var recibido = await servidor.Mensaje.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("RCPT TO:<ana@test.local>", recibido.Sobre);
        Assert.Contains("MAIL FROM:<soporte@test.local>", recibido.Sobre);
        Assert.Contains("Subject: Ticket #7 asignado", recibido.Datos);
        Assert.Contains("Hola Ana", recibido.Datos);
    }

    [Fact]
    public async Task Transport_FailsLoudly_WhenTheServerIsUnreachable()
    {
        var puerto = LibrePuerto(); // nothing listens there
        var transporte = new SmtpEmailTransport(Options.Create(Habilitado(puerto)));

        await Assert.ThrowsAnyAsync<Exception>(() => transporte.SendAsync(new EmailMessage("ana@test.local", "x", "<p>x</p>")));
    }

    private static int LibrePuerto()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var puerto = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return puerto;
    }

    /// <summary>The smallest SMTP server that accepts one message: enough to prove the transport really talks SMTP.</summary>
    private sealed class SmtpDePrueba : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly TaskCompletionSource<(string Sobre, string Datos)> _mensaje = new();

        public SmtpDePrueba()
        {
            _listener.Start();
            _ = Task.Run(Atender);
        }

        public int Puerto => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public Task<(string Sobre, string Datos)> Mensaje => _mensaje.Task;

        private async Task Atender()
        {
            try
            {
                using var cliente = await _listener.AcceptTcpClientAsync();
                using var stream = cliente.GetStream();
                using var lector = new StreamReader(stream, Encoding.ASCII);
                using var escritor = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
                var sobre = new StringBuilder();

                await escritor.WriteLineAsync("220 prueba ESMTP");
                string? linea;
                while ((linea = await lector.ReadLineAsync()) is not null)
                {
                    if (linea.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase) || linea.StartsWith("HELO", StringComparison.OrdinalIgnoreCase))
                        await escritor.WriteLineAsync("250 prueba");
                    else if (linea.StartsWith("MAIL FROM", StringComparison.OrdinalIgnoreCase) || linea.StartsWith("RCPT TO", StringComparison.OrdinalIgnoreCase))
                    {
                        sobre.AppendLine(linea);
                        await escritor.WriteLineAsync("250 ok");
                    }
                    else if (linea.StartsWith("DATA", StringComparison.OrdinalIgnoreCase))
                    {
                        await escritor.WriteLineAsync("354 envía");
                        var datos = new StringBuilder();
                        while ((linea = await lector.ReadLineAsync()) is not null && linea != ".")
                            datos.AppendLine(linea);
                        await escritor.WriteLineAsync("250 recibido");
                        _mensaje.TrySetResult((sobre.ToString(), datos.ToString()));
                    }
                    else if (linea.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
                    {
                        await escritor.WriteLineAsync("221 adiós");
                        break;
                    }
                    else
                        await escritor.WriteLineAsync("250 ok");
                }
            }
            catch (Exception ex)
            {
                _mensaje.TrySetException(ex);
            }
        }

        public void Dispose() => _listener.Stop();
    }
}
