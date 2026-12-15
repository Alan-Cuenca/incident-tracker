using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

[Collection(AppCollection.Name)]
public class TicketLifecycleTests(AppFixture app)
{
    private async Task<int> CrearTicketAsync(IPage page, string titulo, string descripcion, string prioridad = "Alta")
    {
        await page.OpenAsync("/tickets/nuevo");
        await page.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
        await page.GetByLabel("Título").FillAsync(titulo);
        await page.GetByLabel("Descripción").FillAsync(descripcion);
        await page.GetByLabel("Prioridad").SelectOptionAsync(new SelectOptionValue { Label = prioridad });

        await page.ClickUntilAsync(
            page.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
            () => page.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));

        return page.TicketId();
    }

    [E2EFact]
    public async Task ATicketTravelsFromRequesterToTechnicianToExpertAndIsClosedByTheRequester()
    {
        var titulo = $"Sin internet en el laboratorio {Guid.NewGuid():N}"[..48];

        // 1. The requester opens a ticket; the system assigns it to the first-tier technician with the least load.
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        var id = await CrearTicketAsync(usuario, titulo, "Desde las 8:00 la red del laboratorio no responde.");
        await Expect(usuario.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex(Regex.Escape(titulo)) })).ToBeVisibleAsync();
        var asignacion = usuario.GetByText(new Regex(@"Ticket asignado automáticamente a (Tomás|Teresa) Nivel1"));
        await Expect(asignacion).ToBeVisibleAsync();
        // Which of the two technicians gets it depends on the load left by the other tests: read it from the page.
        var cuenta = (await asignacion.TextContentAsync())!.Contains("Tomás") ? "tecnico1" : "tecnico2";

        // 2. The technician sees only the actions of their role and escalates.
        var tecnico = await app.NewPersonAsync();
        await tecnico.LoginDemoAsync(cuenta);
        await tecnico.OpenAsync($"/tickets/{id}");
        await Expect(tecnico.GetByRole(AriaRole.Button, new() { Name = "Asignar" })).ToHaveCountAsync(0);
        await tecnico.ClickUntilAsync(
            tecnico.GetByRole(AriaRole.Button, new() { Name = "Escalar" }),
            () => Expect(tecnico.GetByLabel("Motivo del escalamiento")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await tecnico.GetByLabel("Motivo del escalamiento").FillAsync("Requiere revisar el switch principal");
        await tecnico.Locator("button.btn-warning").ClickAsync();
        await Expect(tecnico.GetByText("Ticket escalado.")).ToBeVisibleAsync();
        await Expect(tecnico.GetByText("Emilio Nivel2").First).ToBeVisibleAsync();

        // 3. The expert resolves it.
        var experto = await app.NewPersonAsync();
        await experto.LoginDemoAsync("experto");
        await experto.OpenAsync($"/tickets/{id}");
        await experto.ClickUntilAsync(
            experto.GetByRole(AriaRole.Button, new() { Name = "Resolver" }),
            () => Expect(experto.GetByLabel("Solución aplicada")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await experto.GetByLabel("Solución aplicada").FillAsync("Se reemplazó el switch principal");
        await experto.GetByRole(AriaRole.Button, new() { Name = "Marcar como resuelto" }).ClickAsync();
        await Expect(experto.GetByText("Ticket resuelto.")).ToBeVisibleAsync();

        // 4. The requester is told, opens the ticket from the notification and closes it.
        await usuario.OpenAsync("/notificaciones");
        await Expect(usuario.GetByRole(AriaRole.Link, new() { NameRegex = new Regex($"Tu ticket #{id} fue resuelto") })).ToBeVisibleAsync();
        await usuario.GetByRole(AriaRole.Link, new() { NameRegex = new Regex($"Tu ticket #{id} fue resuelto") }).ClickAsync();
        await usuario.WaitForURLAsync(new Regex($"/tickets/{id}$"));
        await usuario.ClickUntilAsync(
            usuario.GetByRole(AriaRole.Button, new() { Name = "Confirmar y cerrar" }),
            () => Expect(usuario.GetByText("Ticket cerrado.")).ToBeVisibleAsync(new() { Timeout = 4000 }));
        await Expect(usuario.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("Cerrado") })).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task TheFormShowsTheDeadlineOfTheChosenPriority_AndRejectsAnEmptyTicket()
    {
        var usuario = await app.NewPersonAsync();
        await usuario.LoginDemoAsync("usuario");
        await usuario.OpenAsync("/tickets/nuevo");

        // Seeded SLAs: Urgente 1 h / 2 h, Estándar (Media) 4 h / 24 h.
        await usuario.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
        await usuario.GetByLabel("Prioridad").SelectOptionAsync(new SelectOptionValue { Label = "Urgente" });
        await Expect(usuario.Locator("#plazo")).ToContainTextAsync("resolución en 2 h");
        await usuario.GetByLabel("Prioridad").SelectOptionAsync(new SelectOptionValue { Label = "Media" });
        await Expect(usuario.Locator("#plazo")).ToContainTextAsync("resolución en 24 h");

        await usuario.ClickUntilAsync(
            usuario.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
            () => Expect(usuario.GetByText("El título es obligatorio")).ToBeVisibleAsync(new() { Timeout = 3000 }));
        await Expect(usuario.GetByText("La descripción es obligatoria")).ToBeVisibleAsync();
        Assert.DoesNotMatch(@"/tickets/\d+$", usuario.Url);
    }
}
