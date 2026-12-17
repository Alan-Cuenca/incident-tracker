using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

/// <summary>Attachments, article ratings, notification preferences, reports and the SLA pause.</summary>
[Collection(AppCollection.Name)]
public class ExtrasTests(AppFixture app)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03];

    private async Task<int> NuevoTicketAsync(IPage page, string titulo)
    {
        await page.OpenAsync("/tickets/nuevo");
        await page.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
        await page.GetByLabel("Título").FillAsync(titulo);
        await page.GetByLabel("Descripción").FillAsync("Descripción de prueba del ticket.");
        await page.ClickUntilAsync(
            page.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
            () => page.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));
        return page.TicketId();
    }

    [E2EFact]
    public async Task Attachments_CanBeUploadedDownloadedAndRemoved_AndDangerousFilesAreRefused()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        var id = await NuevoTicketAsync(usuario, $"Adjuntos {Guid.NewGuid():N}"[..30]);
        await usuario.OpenAsync($"/tickets/{id}");
        await Expect(usuario.GetByText("No hay archivos adjuntos.")).ToBeVisibleAsync();

        // An executable is refused, nothing is stored.
        await usuario.Locator("#adjunto").SetInputFilesAsync(new FilePayload { Name = "virus.exe", MimeType = "application/octet-stream", Buffer = Encoding.ASCII.GetBytes("MZ") });
        await Expect(usuario.GetByText("No se admiten archivos")).ToBeVisibleAsync();
        await Expect(usuario.GetByText("No hay archivos adjuntos.")).ToBeVisibleAsync();

        // An image and a text file are accepted.
        await usuario.Locator("#adjunto").SetInputFilesAsync(
        [
            new FilePayload { Name = "captura.png", MimeType = "image/png", Buffer = Png },
            new FilePayload { Name = "notas.txt", MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes("hola desde el adjunto") }
        ]);
        await Expect(usuario.GetByText("2 archivos adjuntados.")).ToBeVisibleAsync();
        await Expect(usuario.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "captura.png" })).ToBeVisibleAsync();

        // Support downloads it: the file arrives intact, as a download.
        var tecnico = await app.NewPersonAsync();
        await tecnico.LoginDemoAsync("tecnico1");
        await tecnico.OpenAsync($"/tickets/{id}");
        var descarga = await tecnico.RunAndWaitForDownloadAsync(() =>
            tecnico.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "notas.txt" }).ClickAsync());
        Assert.Equal("notas.txt", descarga.SuggestedFilename);
        using (var lectura = new StreamReader((await descarga.CreateReadStreamAsync())!))
            Assert.Equal("hola desde el adjunto", await lectura.ReadToEndAsync());

        // The direct address is sent as a download, never rendered, and only to a signed-in user.
        var enlace = tecnico.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "captura.png" });
        var direccion = $"{app.BaseUrl}/{await enlace.GetAttributeAsync("href")}";
        var respuesta = await tecnico.Context.APIRequest.GetAsync(direccion);
        Assert.Equal(200, respuesta.Status);
        Assert.Contains("attachment", respuesta.Headers["content-disposition"]);
        Assert.Equal("nosniff", respuesta.Headers["x-content-type-options"]);
        Assert.Equal("image/png", respuesta.Headers["content-type"]);

        await using var anonimo = await app.Playwright!.APIRequest.NewContextAsync();
        var sinSesion = await anonimo.GetAsync(direccion, new() { MaxRedirects = 0 });
        Assert.NotEqual(200, sinSesion.Status); // redirected to the login, never the file

        // The uploader removes one.
        await usuario.ClickUntilAsync(
            usuario.Locator("#adjuntos li", new() { HasText = "notas.txt" }).GetByRole(AriaRole.Button, new() { Name = "Quitar" }),
            () => Expect(usuario.GetByText("Adjunto eliminado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await Expect(usuario.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "notas.txt" })).ToHaveCountAsync(0);
        await Expect(usuario.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "captura.png" })).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task CommentFiles_TravelWithTheComment_AndThoseOfAnInternalNoteStayHiddenFromTheRequester()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        var id = await NuevoTicketAsync(usuario, $"Comentario con archivo {Guid.NewGuid():N}"[..30]);
        await usuario.OpenAsync($"/tickets/{id}");

        // A refused file leaves no comment behind.
        await usuario.Locator("#archivos-comentario").SetInputFilesAsync(new FilePayload { Name = "virus.exe", MimeType = "application/octet-stream", Buffer = Encoding.ASCII.GetBytes("MZ") });
        await usuario.GetByLabel("Agregar un comentario").FillAsync("Con un ejecutable");
        await usuario.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }).ClickAsync();
        await Expect(usuario.GetByText("No se admiten archivos")).ToBeVisibleAsync();
        await Expect(usuario.Locator(".timeline-body", new() { HasText = "Con un ejecutable" })).ToHaveCountAsync(0);

        // A screenshot sent with the comment shows under it and in the list of attachments.
        await usuario.Locator("#archivos-comentario").SetInputFilesAsync(new FilePayload { Name = "captura.png", MimeType = "image/png", Buffer = Png });
        await Expect(usuario.Locator("#archivos-elegidos")).ToContainTextAsync("captura.png");
        await usuario.GetByLabel("Agregar un comentario").FillAsync("Adjunto la captura");
        await usuario.ClickUntilAsync(
            usuario.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }),
            () => Expect(usuario.GetByText("Comentario agregado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await Expect(usuario.Locator(".timeline-files").GetByRole(AriaRole.Link, new() { Name = "captura.png" })).ToBeVisibleAsync();
        await Expect(usuario.Locator("#adjuntos li", new() { HasText = "captura.png" })).ToContainTextAsync("en un comentario");
        await Expect(usuario.Locator("#archivos-elegidos")).ToHaveCountAsync(0);

        // Support answers with an internal note and a log: the requester sees neither the note nor its file.
        var tecnico = await app.NewPersonAsync();
        await tecnico.LoginDemoAsync("tecnico1");
        await tecnico.OpenAsync($"/tickets/{id}");
        await tecnico.Locator("#archivos-comentario").SetInputFilesAsync(new FilePayload { Name = "servidor.log", MimeType = "text/plain", Buffer = Encoding.UTF8.GetBytes("error 42") });
        await tecnico.GetByLabel("Agregar un comentario").FillAsync("Log del servidor");
        await tecnico.GetByLabel("Nota interna").CheckAsync();
        await tecnico.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }).ClickAsync();
        await Expect(tecnico.Locator(".timeline-files").GetByRole(AriaRole.Link, new() { Name = "servidor.log" })).ToBeVisibleAsync();
        var enlace = await tecnico.Locator(".timeline-files").GetByRole(AriaRole.Link, new() { Name = "servidor.log" }).GetAttributeAsync("href");

        await usuario.OpenAsync($"/tickets/{id}");
        await Expect(usuario.GetByRole(AriaRole.Link, new() { Name = "captura.png" }).First).ToBeVisibleAsync();
        await Expect(usuario.GetByRole(AriaRole.Link, new() { Name = "servidor.log" })).ToHaveCountAsync(0);
        var directo = await usuario.Context.APIRequest.GetAsync($"{app.BaseUrl}/{enlace}");
        Assert.Equal(404, directo.Status); // not even by its address
        Assert.Equal(200, (await tecnico.Context.APIRequest.GetAsync($"{app.BaseUrl}/{enlace}")).Status);
    }

    [E2EFact]
    public async Task Attachments_BigFilesGoThroughTheCircuit_UntilTheLimit()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        var id = await NuevoTicketAsync(usuario, $"Archivos grandes {Guid.NewGuid():N}"[..30]);
        await usuario.OpenAsync($"/tickets/{id}");

        var casiElLimite = new byte[4 * 1024 * 1024 + 512 * 1024];
        Array.Fill(casiElLimite, (byte)'a');
        await usuario.Locator("#adjunto").SetInputFilesAsync(new FilePayload { Name = "grande.txt", MimeType = "text/plain", Buffer = casiElLimite });
        await Expect(usuario.GetByText("Archivo adjuntado.")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await Expect(usuario.Locator("#adjuntos li", new() { HasText = "grande.txt" })).ToContainTextAsync("4.5 MB");

        var demasiado = new byte[6 * 1024 * 1024];
        Array.Fill(demasiado, (byte)'b');
        await usuario.Locator("#adjunto").SetInputFilesAsync(new FilePayload { Name = "enorme.txt", MimeType = "text/plain", Buffer = demasiado });
        await Expect(usuario.GetByText("supera el máximo de 5 MB")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await Expect(usuario.Locator("#adjuntos").GetByRole(AriaRole.Link, new() { Name = "enorme.txt" })).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task Articles_CanBeRated_AndTheAverageUpdates()
    {
        var titulo = $"Calificable {Guid.NewGuid():N}"[..24];
        var tecnico = await app.NewPersonAsync();
        await tecnico.LoginDemoAsync("tecnico1");
        await tecnico.OpenAsync("/conocimiento/nuevo");
        await tecnico.GetByLabel("Título").FillAsync(titulo);
        await tecnico.GetByLabel("Categoría").FillAsync("Pruebas");
        await tecnico.GetByLabel("Contenido").FillAsync("Texto del artículo.");
        await tecnico.GetByLabel("Palabras clave").FillAsync("prueba");
        await tecnico.ClickUntilAsync(
            tecnico.GetByRole(AriaRole.Button, new() { Name = "Guardar" }),
            () => tecnico.WaitForURLAsync(new Regex(@"/conocimiento/\d+$"), new() { Timeout = 6000 }));
        var url = tecnico.Url;
        await Expect(tecnico.Locator("#calificacion")).ToContainTextAsync("Todavía nadie lo calificó");

        // Two people rate it; a second vote from the same person replaces the first.
        await tecnico.ClickUntilAsync(
            tecnico.Locator("#calificacion").GetByRole(AriaRole.Button, new() { Name = "5 estrellas" }),
            () => Expect(tecnico.Locator("#calificacion")).ToContainTextAsync("Tu voto: 5", new() { Timeout = 3000 }));

        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync(new Uri(url).PathAndQuery);
        await usuario.ClickUntilAsync(
            usuario.Locator("#calificacion").GetByRole(AriaRole.Button, new() { Name = "2 estrellas" }),
            () => Expect(usuario.Locator("#calificacion")).ToContainTextAsync("Tu voto: 2", new() { Timeout = 3000 }));
        await Expect(usuario.Locator("#calificacion")).ToContainTextAsync("3.5 de 5 (2 votos)");

        await usuario.Locator("#calificacion").GetByRole(AriaRole.Button, new() { Name = "4 estrellas" }).ClickAsync();
        await Expect(usuario.Locator("#calificacion")).ToContainTextAsync("4.5 de 5 (2 votos)");

        // The list shows the average.
        await usuario.OpenAsync("/conocimiento");
        await Expect(usuario.Locator("a.list-group-item", new() { HasText = titulo })).ToContainTextAsync("★ 4.5 (2)");
    }

    [E2EFact]
    public async Task NotificationPreferences_ArePersistedPerKind()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync("/preferencias");
        var comentariosEnApp = usuario.GetByLabel("Comentan en tus tickets (en la aplicación)");
        var comentariosPorCorreo = usuario.GetByLabel("Comentan en tus tickets (por correo)");
        await Expect(comentariosEnApp).ToBeCheckedAsync();
        await Expect(comentariosPorCorreo).ToBeCheckedAsync();

        // What somebody has to act on cannot be hidden in the app, but its e-mail copy can be dropped.
        var asignacionEnApp = usuario.GetByLabel("Te asignan un ticket (en la aplicación)");
        await Expect(asignacionEnApp).ToBeCheckedAsync();
        await Expect(asignacionEnApp).ToBeDisabledAsync();
        await Expect(usuario.GetByLabel("Te asignan un ticket (por correo)")).ToBeEnabledAsync();

        await comentariosEnApp.UncheckAsync();
        await usuario.GetByLabel("Resuelven un ticket que abriste (por correo)").UncheckAsync();
        await usuario.ClickUntilAsync(
            usuario.GetByRole(AriaRole.Button, new() { Name = "Guardar" }),
            () => Expect(usuario.GetByText("Preferencias guardadas.")).ToBeVisibleAsync(new() { Timeout = 3000 }));

        await usuario.OpenAsync("/preferencias");
        await Expect(usuario.GetByLabel("Comentan en tus tickets (en la aplicación)")).Not.ToBeCheckedAsync();
        await Expect(usuario.GetByLabel("Comentan en tus tickets (por correo)")).ToBeCheckedAsync();
        await Expect(usuario.GetByLabel("Resuelven un ticket que abriste (por correo)")).Not.ToBeCheckedAsync();
        await Expect(usuario.GetByLabel("Resuelven un ticket que abriste (en la aplicación)")).ToBeCheckedAsync();

        // Without e-mail at all, the per-kind e-mail boxes have nothing to choose.
        await usuario.GetByLabel("Recibir también cada notificación por correo").UncheckAsync();
        await Expect(usuario.GetByLabel("Comentan en tus tickets (por correo)")).ToBeDisabledAsync();
        await usuario.ClickUntilAsync(
            usuario.GetByRole(AriaRole.Button, new() { Name = "Guardar" }),
            () => Expect(usuario.GetByText("Preferencias guardadas.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await usuario.OpenAsync("/preferencias");
        await Expect(usuario.GetByLabel("Recibir también cada notificación por correo")).Not.ToBeCheckedAsync();
        await Expect(usuario.GetByLabel("Resuelven un ticket que abriste (por correo)")).ToBeDisabledAsync();
    }

    [E2EFact]
    public async Task Reports_AreForSupervisorsOnly_AndCountTheTicketsOfThePeriod()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await Expect(usuario.GetByRole(AriaRole.Link, new() { Name = "Reportes" })).ToHaveCountAsync(0);
        await NuevoTicketAsync(usuario, $"Para el reporte {Guid.NewGuid():N}"[..30]);
        await usuario.OpenAsync("/reportes");
        await Expect(usuario.GetByText("Esta sección es solo para supervisores")).ToBeVisibleAsync();

        var spoc = await app.NewPersonAsync();
        await spoc.LoginDemoAsync("spoc");
        await Expect(spoc.GetByRole(AriaRole.Link, new() { Name = "Reportes" })).ToBeVisibleAsync();
        await spoc.OpenAsync("/reportes");
        await Expect(spoc.Locator("#r-total")).Not.ToHaveTextAsync("0");
        await Expect(spoc.GetByRole(AriaRole.Heading, new() { Name = "Por servicio" })).ToBeVisibleAsync();
        await Expect(spoc.GetByRole(AriaRole.Cell, new() { Name = "Red e Internet" })).ToBeVisibleAsync();
        await Expect(spoc.GetByRole(AriaRole.Heading, new() { Name = "Por agente asignado" })).ToBeVisibleAsync();

        // The trend: one hover target per day, with what was opened and resolved, and the same figures as a table.
        var grafico = spoc.GetByRole(AriaRole.Img, new() { Name = "Tickets creados y resueltos en el período" });
        await Expect(grafico).ToBeVisibleAsync();
        await Expect(spoc.Locator(".tg-punto")).ToHaveCountAsync(30);
        await spoc.Locator(".tg-punto .tg-hit").Last.HoverAsync();
        await Expect(spoc.Locator(".tg-punto:hover .tg-tip")).ToBeVisibleAsync();
        await spoc.GetByText("Ver como tabla").ClickAsync();
        await Expect(spoc.GetByRole(AriaRole.Columnheader, new() { Name = "Creados" }).First).ToBeVisibleAsync();

        // A period without tickets says so.
        await spoc.Locator("#desde").FillAsync("2020-01-01");
        await spoc.Locator("#hasta").FillAsync("2020-01-31");
        await spoc.ClickUntilAsync(
            spoc.GetByRole(AriaRole.Button, new() { Name = "Generar" }),
            () => Expect(spoc.GetByText("No se abrió ningún ticket en ese período.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await Expect(spoc.Locator(".tendencia-svg")).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task TheReportCanBeDownloadedAsCsv_ButNotByWhoCannotSeeIt()
    {
        var spoc = await app.NewPersonAsync();
        await spoc.LoginDemoAsync("spoc");
        await spoc.OpenAsync("/reportes");
        await Expect(spoc.Locator("#r-total")).Not.ToHaveTextAsync("0");

        var descarga = await spoc.RunAndWaitForDownloadAsync(
            () => spoc.GetByRole(AriaRole.Link, new() { Name = "Exportar CSV" }).ClickAsync());
        Assert.EndsWith(".csv", descarga.SuggestedFilename);
        var contenido = await File.ReadAllBytesAsync(await descarga.PathAsync() ?? throw new InvalidOperationException("No file"));
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, contenido[..3]); // Excel needs the mark to read the accents
        var csv = Encoding.UTF8.GetString(contenido, 3, contenido.Length - 3);
        Assert.StartsWith("Grupo;Nombre;Total;", csv);
        Assert.Contains("General;Todos los tickets;", csv);
        Assert.Contains("Servicio;Red e Internet;", csv);
        Assert.Contains("Tendencia por día;", csv);

        // A requester has no access to reports, and neither to their file.
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        var respuesta = await usuario.Context.APIRequest.GetAsync("reportes/exportar?desde=2020-01-01&hasta=2030-01-01");
        Assert.Equal(403, respuesta.Status);

        // Nor does somebody who has not signed in.
        var anonimo = await app.NewPersonAsync();
        var sinSesion = await anonimo.Context.APIRequest.GetAsync("reportes/exportar?desde=2020-01-01&hasta=2030-01-01", new() { MaxRedirects = 0 });
        Assert.NotEqual(200, sinSesion.Status);
    }

    [E2EFact]
    public async Task WaitingForTheRequester_StopsTheSlaClock_AndResumingStartsItAgain()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        var id = await NuevoTicketAsync(usuario, $"Pausa del SLA {Guid.NewGuid():N}"[..30]);
        await usuario.OpenAsync($"/tickets/{id}");
        await Expect(usuario.GetByText("vence en")).ToBeVisibleAsync();
        await Expect(usuario.GetByText("en pausa")).ToHaveCountAsync(0);

        // Whoever got it assigned (the demo support accounts share the load) or a supervisor can change the state.
        var spoc = await app.NewPersonAsync();
        await spoc.LoginDemoAsync("spoc");
        await spoc.OpenAsync($"/tickets/{id}");
        await spoc.ClickUntilAsync(
            spoc.GetByRole(AriaRole.Button, new() { Name = "Cambiar estado" }),
            () => Expect(spoc.GetByLabel("Nuevo estado")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await spoc.GetByLabel("Nuevo estado").SelectOptionAsync(new SelectOptionValue { Label = "Pendiente del usuario" });
        await spoc.GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        await Expect(spoc.GetByText("Estado actualizado.")).ToBeVisibleAsync();
        await Expect(spoc.GetByText("en pausa (espera al solicitante)")).ToBeVisibleAsync();

        await spoc.GetByRole(AriaRole.Button, new() { Name = "Cambiar estado" }).ClickAsync();
        await spoc.GetByLabel("Nuevo estado").SelectOptionAsync(new SelectOptionValue { Label = "En progreso" });
        await spoc.GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        await Expect(spoc.GetByText("en pausa")).ToHaveCountAsync(0);
        await Expect(spoc.GetByText("vence en")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task AnAdministratorCanMakeAnSlaCountBusinessHours_AndTheFormSaysSo()
    {
        var admin = await app.NewPersonAsync();
        await admin.LoginAsync(AppFixture.AdminEmail);
        await admin.OpenAsync("/admin/slas");

        // Make the SLA of "Media" priority business-hours only.
        var fila = admin.Locator("tbody tr", new() { HasText = "Media" }).First;
        await admin.ClickUntilAsync(
            fila.GetByRole(AriaRole.Button, new() { Name = "Editar" }),
            () => Expect(admin.GetByLabel("Contar solo horas laborables")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await admin.GetByLabel("Contar solo horas laborables").CheckAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        await Expect(admin.GetByText("guardado.")).ToBeVisibleAsync();
        await Expect(admin.Locator("tbody tr", new() { HasText = "Media" }).First).ToContainTextAsync("Horas laborables");

        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync("/tickets/nuevo");
        await usuario.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
        await usuario.GetByLabel("Prioridad").SelectOptionAsync(new SelectOptionValue { Label = "Media" });
        await Expect(usuario.Locator("#plazo")).ToContainTextAsync("laborables");
    }
}
