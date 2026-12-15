using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

[Collection(AppCollection.Name)]
public class AccessAndCollaborationTests(AppFixture app)
{
    [E2EFact]
    public async Task OnlyAdministratorsGetTheAdministrationArea()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await Expect(usuario.GetByRole(AriaRole.Link, new() { Name = "Administración" })).ToHaveCountAsync(0);
        await usuario.OpenAsync("/admin/usuarios");
        await Expect(usuario.GetByText("Esta sección es solo para administradores.")).ToBeVisibleAsync();

        var admin = await app.NewPersonAsync();
        await admin.LoginAsync(AppFixture.AdminEmail);
        await Expect(admin.GetByRole(AriaRole.Link, new() { Name = "Administración" })).ToBeVisibleAsync();
        await admin.OpenAsync("/admin/usuarios");
        await Expect(admin.GetByRole(AriaRole.Cell, new() { Name = $"usuario@{AppFixture.Dominio}" })).ToBeVisibleAsync();
        await admin.OpenAsync("/admin/slas");
        await Expect(admin.GetByRole(AriaRole.Cell, new() { NameRegex = new Regex("^Urgente") }).First).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task AnAdministratorCanCreateAnSlaAndAServiceThatThenAppearsOnTheTicketForm()
    {
        var nombre = $"Laboratorio {Guid.NewGuid():N}"[..20];

        var admin = await app.NewPersonAsync();
        await admin.LoginAsync(AppFixture.AdminEmail);
        await admin.OpenAsync("/admin/servicios");
        await admin.ClickUntilAsync(
            admin.GetByRole(AriaRole.Button, new() { Name = "Nuevo servicio" }),
            () => Expect(admin.GetByLabel("Nombre")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await admin.GetByLabel("Nombre").FillAsync(nombre);
        await admin.GetByLabel("Área").FillAsync("Aulas");
        await admin.GetByLabel("Descripción").FillAsync("Equipos de los laboratorios");
        await admin.GetByLabel("Responsable").SelectOptionAsync(new SelectOptionValue { Label = "Sara Punto" });
        await admin.GetByLabel("SLA por defecto").SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await admin.GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        await Expect(admin.GetByText($"Servicio «{nombre}» guardado.")).ToBeVisibleAsync();

        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync("/tickets/nuevo");
        await Expect(usuario.GetByLabel("Servicio").Locator($"option:text-is('{nombre}')")).ToHaveCountAsync(1);
    }

    [E2EFact]
    public async Task CommentsAreSharedButInternalNotesStayWithSupport()
    {
        var titulo = $"Pantalla negra en el proyector {Guid.NewGuid():N}"[..46];
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync("/tickets/nuevo");
        await usuario.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Equipos y laboratorios" });
        await usuario.GetByLabel("Título").FillAsync(titulo);
        await usuario.GetByLabel("Descripción").FillAsync("El proyector del aula 4 no muestra imagen.");
        await usuario.ClickUntilAsync(
            usuario.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
            () => usuario.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));
        var id = usuario.TicketId();

        // The assigned technician answers publicly and leaves an internal note.
        var tecnico = await app.NewPersonAsync();
        await tecnico.LoginDemoAsync("tecnico1");
        await tecnico.OpenAsync($"/tickets/{id}");
        await tecnico.GetByLabel("Agregar un comentario").FillAsync("Voy hacia el aula 4");
        await tecnico.ClickUntilAsync(
            tecnico.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }),
            () => Expect(tecnico.GetByText("Comentario agregado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await tecnico.GetByLabel("Agregar un comentario").FillAsync("Posible cable HDMI dañado");
        await tecnico.GetByLabel("Nota interna").CheckAsync();
        await tecnico.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }).ClickAsync();
        await Expect(tecnico.GetByText("Posible cable HDMI dañado")).ToBeVisibleAsync();

        // The requester reads the public comment and answers; the note stays hidden from them.
        await usuario.OpenAsync($"/tickets/{id}");
        await Expect(usuario.GetByText("Voy hacia el aula 4")).ToBeVisibleAsync();
        await Expect(usuario.GetByText("Posible cable HDMI dañado")).ToHaveCountAsync(0);
        await Expect(usuario.GetByLabel("Nota interna")).ToHaveCountAsync(0);
        await usuario.GetByLabel("Agregar un comentario").FillAsync("Gracias, aquí los espero");
        await usuario.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }).ClickAsync();
        await Expect(usuario.GetByText("Comentario agregado.")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task KnowledgeBase_SupportWritesPrivateAndPublicArticles_TheRequesterOnlyFindsThePublicOnes()
    {
        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var publico = $"Reiniciar el proyector {sufijo}";
        var privado = $"Clave del router {sufijo}";

        var tecnico = await app.NewPersonAsync();
        await tecnico.LoginDemoAsync("tecnico1");
        await Crear(tecnico, publico, "Mantén pulsado el botón de encendido 10 segundos.", esPublico: true);
        await Crear(tecnico, privado, "La contraseña del router está en la caja fuerte.", esPublico: false);

        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync("/conocimiento");
        await Expect(usuario.GetByRole(AriaRole.Button, new() { Name = "Nuevo artículo" })).ToHaveCountAsync(0);
        await usuario.GetByLabel("Buscar", new() { Exact = true }).FillAsync(sufijo);
        await usuario.GetByRole(AriaRole.Button, new() { Name = "Buscar" }).ClickAsync();
        await Expect(usuario.GetByText(publico)).ToBeVisibleAsync();
        await Expect(usuario.GetByText(privado)).ToHaveCountAsync(0);

        // Even knowing the address, the private article does not open.
        await tecnico.OpenAsync("/conocimiento");
        await tecnico.GetByLabel("Buscar", new() { Exact = true }).FillAsync(privado);
        await tecnico.GetByRole(AriaRole.Button, new() { Name = "Buscar" }).ClickAsync();
        await tecnico.GetByText(privado).First.ClickAsync();
        await tecnico.WaitForURLAsync(new Regex(@"/conocimiento/\d+$"));
        var urlPrivada = tecnico.Url;
        await usuario.GotoAsync(urlPrivada);
        await Expect(usuario.GetByText("No se encontró el artículo")).ToBeVisibleAsync();

        static async Task Crear(IPage page, string titulo, string contenido, bool esPublico)
        {
            await page.OpenAsync("/conocimiento/nuevo");
            await page.GetByLabel("Título").FillAsync(titulo);
            await page.GetByLabel("Categoría").FillAsync("Pruebas");
            await page.GetByLabel("Contenido").FillAsync(contenido);
            await page.GetByLabel("Palabras clave").FillAsync("prueba");
            if (!esPublico)
                await page.GetByLabel("Público").UncheckAsync();
            await page.ClickUntilAsync(
                page.GetByRole(AriaRole.Button, new() { Name = "Guardar" }),
                () => page.WaitForURLAsync(new Regex(@"/conocimiento/\d+$"), new() { Timeout = 6000 }));
        }
    }
}
