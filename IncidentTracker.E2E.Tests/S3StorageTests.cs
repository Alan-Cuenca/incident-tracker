using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

/// <summary>Runs only against a real S3 service, which the CI does not have; see the README ("File storage").</summary>
public sealed class E2ES3FactAttribute : FactAttribute
{
    public static readonly string[] Variables = ["E2E_S3_ENDPOINT", "E2E_S3_BUCKET", "E2E_S3_ACCESS_KEY", "E2E_S3_SECRET_KEY"];

    public E2ES3FactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(E2EFactAttribute.ConnectionStringVariable)))
            Skip = $"Set {E2EFactAttribute.ConnectionStringVariable} to run the browser tests (see README).";
        else if (Variables.Any(v => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(v))))
            Skip = $"Set {string.Join(", ", Variables)} to a running S3 service and an existing bucket to run this test.";
    }
}

public class S3StorageTests
{
    [E2ES3Fact]
    public async Task WithS3Configured_FilesOfTicketsAndCommentsAreStoredAndServedFromTheBucket()
    {
        var propia = new AppFixture();
        propia.Settings["Storage__Provider"] = "S3";
        propia.Settings["Storage__S3__Endpoint"] = Environment.GetEnvironmentVariable("E2E_S3_ENDPOINT")!;
        propia.Settings["Storage__S3__Bucket"] = Environment.GetEnvironmentVariable("E2E_S3_BUCKET")!;
        propia.Settings["Storage__S3__Prefix"] = $"e2e-{Guid.NewGuid():N}";
        propia.Settings["Storage__S3__AccessKey"] = Environment.GetEnvironmentVariable("E2E_S3_ACCESS_KEY")!;
        propia.Settings["Storage__S3__SecretKey"] = Environment.GetEnvironmentVariable("E2E_S3_SECRET_KEY")!;
        try
        {
            await propia.InitializeAsync(); // the app checks the bucket on startup, so a wrong setting fails here
            var usuario = await propia.NewPersonAsync();
            await usuario.LoginDemoAsync("usuario");

            await usuario.OpenAsync("/tickets/nuevo");
            await usuario.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
            await usuario.GetByLabel("Título").FillAsync("Archivos en S3");
            await usuario.GetByLabel("Descripción").FillAsync("Descripción de prueba del ticket.");
            await usuario.ClickUntilAsync(
                usuario.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
                () => usuario.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));
            var id = usuario.TicketId();

            await usuario.Locator("#adjunto").SetInputFilesAsync(new FilePayload { Name = "notas.txt", MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes("hola desde el bucket") });
            await Expect(usuario.GetByText("Archivo adjuntado.")).ToBeVisibleAsync();
            await usuario.Locator("#archivos-comentario").SetInputFilesAsync(new FilePayload { Name = "log.txt", MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes("error 42") });
            await usuario.GetByLabel("Agregar un comentario").FillAsync("Con un log");
            await usuario.ClickUntilAsync(
                usuario.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }),
                () => Expect(usuario.GetByText("Comentario agregado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));

            var tecnico = await propia.NewPersonAsync();
            await tecnico.LoginDemoAsync("tecnico1");
            await tecnico.OpenAsync($"/tickets/{id}");
            foreach (var (nombre, texto) in new[] { ("notas.txt", "hola desde el bucket"), ("log.txt", "error 42") })
            {
                var enlace = tecnico.GetByRole(AriaRole.Link, new() { Name = nombre }).First;
                var descarga = await tecnico.RunAndWaitForDownloadAsync(() => enlace.ClickAsync());
                Assert.Equal(nombre, descarga.SuggestedFilename);
                using var lectura = new StreamReader((await descarga.CreateReadStreamAsync())!);
                Assert.Equal(texto, await lectura.ReadToEndAsync());
            }

            await usuario.OpenAsync($"/tickets/{id}");
            await usuario.ClickUntilAsync(
                usuario.Locator("#adjuntos li", new() { HasText = "notas.txt" }).GetByRole(AriaRole.Button, new() { Name = "Quitar" }),
                () => Expect(usuario.GetByText("Adjunto eliminado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        }
        finally
        {
            await propia.DisposeAsync();
        }
    }
}
