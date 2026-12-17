using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

/// <summary>Needs the app started with a folder for the files, so it runs its own.</summary>
public class StorageSettingsTests
{
    [E2EFact]
    public async Task WithAFolderConfigured_FilesOfTicketsAndCommentsLiveThereAndNotInTheDatabase()
    {
        var carpeta = Directory.CreateTempSubdirectory("it-archivos-");
        var propia = new AppFixture();
        propia.Settings["Storage__Provider"] = "Folder";
        propia.Settings["Storage__Path"] = carpeta.FullName;
        try
        {
            await propia.InitializeAsync();
            var usuario = await propia.NewPersonAsync();
            await usuario.LoginDemoAsync("usuario");

            await usuario.OpenAsync("/tickets/nuevo");
            await usuario.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
            await usuario.GetByLabel("Título").FillAsync("Archivos en carpeta");
            await usuario.GetByLabel("Descripción").FillAsync("Descripción de prueba del ticket.");
            await usuario.ClickUntilAsync(
                usuario.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
                () => usuario.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));
            var id = usuario.TicketId();

            // One file attached to the ticket, one sent with a comment.
            await usuario.Locator("#adjunto").SetInputFilesAsync(new FilePayload { Name = "notas.txt", MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes("hola desde la carpeta") });
            await Expect(usuario.GetByText("Archivo adjuntado.")).ToBeVisibleAsync();
            await usuario.Locator("#archivos-comentario").SetInputFilesAsync(new FilePayload { Name = "log.txt", MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes("error 42") });
            await usuario.GetByLabel("Agregar un comentario").FillAsync("Con un log");
            await usuario.ClickUntilAsync(
                usuario.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }),
                () => Expect(usuario.GetByText("Comentario agregado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));

            // Both are on disk, under month folders, with names that say nothing about them...
            var archivos = carpeta.GetFiles("*", SearchOption.AllDirectories);
            Assert.Equal(2, archivos.Length);
            Assert.All(archivos, a => Assert.Matches(@"^[0-9a-f]{32}$", a.Name));
            Assert.Equal(new[] { "error 42", "hola desde la carpeta" }, archivos.Select(a => File.ReadAllText(a.FullName)).Order());

            // ...and they still download through the app, with their own names.
            var tecnico = await propia.NewPersonAsync();
            await tecnico.LoginDemoAsync("tecnico1");
            await tecnico.OpenAsync($"/tickets/{id}");
            var descarga = await tecnico.RunAndWaitForDownloadAsync(() =>
                tecnico.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "notas.txt" }).ClickAsync());
            Assert.Equal("notas.txt", descarga.SuggestedFilename);
            using (var lectura = new StreamReader((await descarga.CreateReadStreamAsync())!))
                Assert.Equal("hola desde la carpeta", await lectura.ReadToEndAsync());

            // Removing the attachment removes its file.
            await usuario.OpenAsync($"/tickets/{id}");
            await usuario.ClickUntilAsync(
                usuario.Locator("#adjuntos li", new() { HasText = "notas.txt" }).GetByRole(AriaRole.Button, new() { Name = "Quitar" }),
                () => Expect(usuario.GetByText("Adjunto eliminado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
            Assert.Single(carpeta.GetFiles("*", SearchOption.AllDirectories));
        }
        finally
        {
            await propia.DisposeAsync();
            carpeta.Delete(recursive: true);
        }
    }
}
