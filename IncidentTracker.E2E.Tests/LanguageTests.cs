using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

/// <summary>Spanish is the default; the ES/EN buttons change the language and the choice is kept in a cookie.</summary>
[Collection(AppCollection.Name)]
public class LanguageTests(AppFixture app)
{
    [E2EFact]
    public async Task TheLandingAndTheStaticLoginPage_SwitchLanguageAndRememberIt()
    {
        var page = await app.NewPersonAsync();
        await page.GotoAsync("/");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Resuelve cada incidente antes de que venza su plazo.");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "es");

        await Idioma(page, "EN").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Resolve every incident before its deadline.");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "en");
        await Expect(Idioma(page, "EN")).ToHaveAttributeAsync("aria-pressed", "true");

        // The static account pages read the same cookie, validation messages included.
        await page.GotoAsync("/Account/Login");
        await Expect(page.GetByPlaceholder("user@company.com")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Log in", Exact = true }).ClickAsync();
        await Expect(page.GetByText("Enter your e-mail address.").First).ToBeVisibleAsync();

        await page.Locator("#login-email").FillAsync("nadie@incidenttracker.test");
        await page.Locator("#login-password").FillAsync("no-es-esta");
        await page.GetByRole(AriaRole.Button, new() { Name = "Log in", Exact = true }).ClickAsync();
        await Expect(page.GetByText("the e-mail and password do not match")).ToBeVisibleAsync();

        // And it can be changed back from there.
        await Idioma(page, "ES").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Ingresar" })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/Account/Login$"));
        await page.ReloadAsync();
        await Expect(page.GetByPlaceholder("usuario@empresa.com")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task InsideTheApp_TheSideMenuSwitchesLanguage_StoredHistoryAndRulesIncluded()
    {
        var page = await app.NewPersonAsync();
        await page.LoginDemoAsync("usuario");
        await page.OpenAsync("/tickets/nuevo");
        await page.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
        await page.GetByLabel("Título").FillAsync($"Idioma {Guid.NewGuid():N}"[..24]);
        await page.GetByLabel("Descripción").FillAsync("Descripción de prueba del ticket.");
        await page.ClickUntilAsync(
            page.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
            () => page.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));
        var id = page.TicketId();
        await Expect(page.GetByText("Ticket asignado automáticamente a")).ToBeVisibleAsync();

        // The switch keeps the person on the same page; what was stored in Spanish is shown in English.
        await Idioma(page, "EN").ClickAsync();
        await page.WaitForURLAsync(new Regex($"/tickets/{id}$"));
        await page.OpenAsync($"/tickets/{id}"); // waits for the circuit, which must stay in English
        await Expect(page.GetByText("Ticket assigned automatically to")).ToBeVisibleAsync();
        await Expect(page.GetByText("Ticket created")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign out" })).ToBeVisibleAsync();

        await page.OpenAsync("/tickets/nuevo");
        await page.ClickUntilAsync(
            page.GetByRole(AriaRole.Button, new() { Name = "Create ticket" }),
            () => Expect(page.GetByText("Title is required")).ToBeVisibleAsync(new() { Timeout = 3000 }));

        // The account pages, rendered on the server without a circuit, follow too.
        await page.GotoAsync("/Account/Manage");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My account" })).ToBeVisibleAsync();

        await page.OpenAsync("/");
        await Idioma(page, "ES").ClickAsync();
        await Expect(page.GetByText("Hola,")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task TheVisitorLanding_NeedsNoCircuit_AndSurvivesSwitchingLanguageBackAndForth()
    {
        var page = await app.NewPersonAsync();
        var sockets = new List<string>();
        page.WebSocket += (_, socket) => sockets.Add(socket.Url);
        await page.GotoAsync("/");

        foreach (var (boton, titulo) in new[]
        {
            ("EN", "Resolve every incident before its deadline."),
            ("ES", "Resuelve cada incidente antes de que venza su plazo."),
            ("EN", "Resolve every incident before its deadline."),
            ("ES", "Resuelve cada incidente antes de que venza su plazo.")
        })
        {
            await Idioma(page, boton).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(titulo);
        }

        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Empty(sockets);
        await Expect(page.Locator("html")).ToHaveAttributeAsync("translate", "no");
    }

    private static ILocator Idioma(IPage page, string codigo) =>
        page.Locator(".selector-idioma").GetByRole(AriaRole.Button, new() { Name = codigo, Exact = true });
}
