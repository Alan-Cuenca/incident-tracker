using System.Net;
using static Microsoft.Playwright.Assertions;
using Microsoft.Playwright;

namespace IncidentTracker.E2E.Tests;

[Collection(AppCollection.Name)]
public class SecurityTests(AppFixture app)
{
    [E2EFact]
    public async Task PagesComeWithSecurityHeaders()
    {
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        foreach (var ruta in new[] { "/", "/Account/Login", "/app.css" })
        {
            using var respuesta = await http.GetAsync(ruta);
            string Cabecera(string nombre) => string.Join(",", respuesta.Headers.GetValues(nombre));

            Assert.Contains("script-src 'self';", Cabecera("Content-Security-Policy"));
            Assert.Contains("frame-ancestors 'none'", Cabecera("Content-Security-Policy"));
            Assert.Equal("nosniff", Cabecera("X-Content-Type-Options"));
            Assert.Equal("DENY", Cabecera("X-Frame-Options"));
            Assert.Equal("same-origin", Cabecera("Referrer-Policy"));
        }
    }

    [E2EFact]
    public async Task TheContentPolicyBlocksNothingTheAppUses()
    {
        var page = await app.NewPersonAsync();
        var bloqueos = new List<string>();
        page.Console += (_, m) => { if (m.Text.Contains("Content Security Policy")) bloqueos.Add(m.Text); };

        await page.GotoAsync("/");
        await page.LoginAsync(AppFixture.AdminEmail);
        foreach (var ruta in new[] { "/", "/tickets", "/tickets/nuevo", "/conocimiento", "/reportes", "/admin/usuarios", "/preferencias", "/Account/Manage" })
            await page.OpenAsync(ruta);

        Assert.Empty(bloqueos);
    }

    [E2EFact]
    public async Task OnAPhone_TheMenuClosesAfterChoosingALink()
    {
        var page = await app.NewPersonAsync();
        await page.SetViewportSizeAsync(390, 800);
        // Not LoginDemoAsync: it looks for the side menu, which a phone keeps closed.
        await page.GotoAsync("/Account/Login");
        await page.Locator("#login-email").FillAsync($"usuario@{AppFixture.Dominio}");
        await page.Locator("#login-password").FillAsync(AppFixture.Password);
        await page.Locator("button.auth-submit").ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/");
        await page.OpenAsync("/preferencias");

        await page.Locator(".navbar-toggler").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Tickets", Exact = true }).ClickAsync();

        await page.WaitForURLAsync("**/tickets");
        await Expect(page.Locator(".nav-scrollable")).ToBeHiddenAsync();
    }

    [E2EFact]
    public async Task AfterFiveWrongPasswords_TheAccountIsLockedEvenForTheRightOne()
    {
        // An account of its own, so no other test meets a locked one.
        var correo = $"bloqueo-{Guid.NewGuid():N}@{AppFixture.Dominio}";
        var nueva = await app.NewPersonAsync();
        await nueva.GotoAsync("/Account/Register");
        await nueva.Locator("#reg-nombres").FillAsync("Cuenta");
        await nueva.Locator("#reg-apellidos").FillAsync("Bloqueada");
        await nueva.Locator("#reg-email").FillAsync(correo);
        await nueva.Locator("#reg-password").FillAsync(AppFixture.Password);
        await nueva.Locator("#reg-confirm").FillAsync(AppFixture.Password);
        await nueva.Locator("button.auth-submit").ClickAsync();
        await Expect(nueva.Locator(".nav-selector")).ToBeVisibleAsync();

        var page = await app.NewPersonAsync();
        async Task Intentar(string clave)
        {
            await page.GotoAsync("/Account/Login");
            await page.Locator("#login-email").FillAsync(correo);
            await page.Locator("#login-password").FillAsync(clave);
            await page.Locator("button.auth-submit").ClickAsync();
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        }

        for (var intento = 0; intento < 5; intento++)
            await Intentar("Incorrecta!2026");
        await Intentar(AppFixture.Password);

        await page.WaitForURLAsync("**/Account/Lockout");
    }
}

[Collection(AppCollection.Name)]
public class AccountCreationTests(AppFixture app)
{
    [E2EFact]
    public async Task AnAdministratorCreatesAnAccount_AndThatPersonCanSignIn()
    {
        var correo = $"alta-{Guid.NewGuid():N}@{AppFixture.Dominio}";
        var admin = await app.NewPersonAsync();
        await admin.LoginAsync(AppFixture.AdminEmail);
        await admin.OpenAsync("/admin/usuarios");
        await admin.ClickUntilAsync(
            admin.GetByRole(AriaRole.Button, new() { Name = "Nuevo usuario" }),
            () => Expect(admin.Locator("#alta-correo")).ToBeVisibleAsync(new() { Timeout = 3000 }));

        await admin.Locator("#alta-nombres").FillAsync("Persona");
        await admin.Locator("#alta-apellidos").FillAsync("Nueva");
        await admin.Locator("#alta-correo").FillAsync(correo);
        var crear = admin.GetByRole(AriaRole.Button, new() { Name = "Crear usuario" });

        // The password policy applies here too.
        await admin.Locator("#alta-clave").FillAsync("Corta1!");
        await crear.ClickAsync();
        await Expect(admin.GetByRole(AriaRole.Alert)).ToContainTextAsync("10");

        await admin.Locator("#alta-clave").FillAsync(AppFixture.Password);
        await crear.ClickAsync();
        await Expect(admin.GetByText("Usuario creado. Ya puedes asignarle un rol.")).ToBeVisibleAsync();
        await Expect(admin.GetByRole(AriaRole.Cell, new() { Name = correo })).ToBeVisibleAsync();

        var persona = await app.NewPersonAsync();
        await persona.LoginAsync(correo);
    }
}

/// <summary>These need the app started with other settings, so they run their own.</summary>
public class SecuritySettingsTests
{
    [E2EFact]
    public async Task AccountFormsAreRateLimited_AndCookieKeysAreKeptWhereConfigured()
    {
        var claves = Directory.CreateTempSubdirectory("it-keys-");
        var propia = new AppFixture();
        propia.Settings["Security__AccountRequestsPerMinute"] = "5";
        propia.Settings["DataProtection__KeysPath"] = claves.FullName;
        try
        {
            await propia.InitializeAsync();
            using var http = new HttpClient { BaseAddress = new Uri(propia.BaseUrl) };
            (await http.GetAsync("/Account/Login")).EnsureSuccessStatusCode();

            var estados = new List<HttpStatusCode>();
            for (var intento = 0; intento < 7; intento++)
                estados.Add((await http.PostAsync("/Account/Login", new FormUrlEncodedContent([]))).StatusCode);

            Assert.DoesNotContain(HttpStatusCode.TooManyRequests, estados.Take(5));
            Assert.All(estados.Skip(5), e => Assert.Equal(HttpStatusCode.TooManyRequests, e));
            // Reading pages is not limited.
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/Account/Login")).StatusCode);
            Assert.NotEmpty(claves.GetFiles("key-*.xml"));
        }
        finally
        {
            await propia.DisposeAsync();
            claves.Delete(recursive: true);
        }
    }

    [E2EFact]
    public async Task WithRegistrationClosed_NobodyIsOfferedAnAccount()
    {
        var propia = new AppFixture();
        propia.Settings["Identity__AllowRegistration"] = "false";
        try
        {
            await propia.InitializeAsync();
            var page = await propia.NewPersonAsync();

            await page.GotoAsync("/Account/Register");
            await Expect(page.GetByText("El registro está cerrado. Pide una cuenta a un administrador.")).ToBeVisibleAsync();
            await Expect(page.Locator("#reg-email")).ToHaveCountAsync(0);

            foreach (var ruta in new[] { "/", "/Account/Login" })
            {
                await page.GotoAsync(ruta);
                await Expect(page.Locator("a[href*='Account/Register']")).ToHaveCountAsync(0);
            }
        }
        finally
        {
            await propia.DisposeAsync();
        }
    }
}
