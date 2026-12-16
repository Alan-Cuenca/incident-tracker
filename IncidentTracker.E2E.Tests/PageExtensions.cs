using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace IncidentTracker.E2E.Tests;

public static class PageExtensions
{
    /// <summary>A fresh browser context (own cookies) = one signed-in person.</summary>
    public static async Task<IPage> NewPersonAsync(this AppFixture app)
    {
        var context = await app.Browser!.NewContextAsync(new BrowserNewContextOptions { Locale = "es-EC", BaseURL = app.BaseUrl });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);
        return page;
    }

    public static async Task LoginAsync(this IPage page, string email, string password = AppFixture.Password)
    {
        await page.GotoAsync("/Account/Login");
        // By id and class, so it works in either language.
        await page.Locator("#login-email").FillAsync(email);
        await page.Locator("#login-password").FillAsync(password);
        await page.Locator("button.auth-submit").ClickAsync();
        await Assertions.Expect(page.Locator(".nav-selector")).ToBeVisibleAsync(); // the side menu: signed in
    }

    public static Task LoginDemoAsync(this IPage page, string local) =>
        page.LoginAsync($"{local}@{AppFixture.Dominio}");

    /// <summary>
    /// Opens an interactive (Blazor Server) page and waits until its circuit is live: a click made before that
    /// is lost, because the server-rendered HTML is shown first and only then wired to the server.
    /// </summary>
    public static async Task OpenAsync(this IPage page, string path)
    {
        await page.GotoAsync(path);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.WaitForFunctionAsync("() => !!window.Blazor");
        await Task.Delay(400); // the websocket handshake itself is not observable
    }

    /// <summary>Clicks and waits for the outcome; if the page was not interactive yet, clicks again (up to 3 times).</summary>
    public static async Task ClickUntilAsync(this IPage page, ILocator boton, Func<Task> resultado)
    {
        Exception? ultimo = null;
        for (var intento = 0; intento < 3; intento++)
        {
            await boton.ClickAsync();
            try
            {
                await resultado();
                return;
            }
            catch (PlaywrightException ex)
            {
                ultimo = ex;
            }
        }
        throw ultimo!;
    }

    public static async Task LogoutAsync(this IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Cerrar sesión" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Iniciar sesión" }).First).ToBeVisibleAsync();
    }

    public static int TicketId(this IPage page)
    {
        var m = Regex.Match(page.Url, @"/tickets/(\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : throw new InvalidOperationException("Not on a ticket page: " + page.Url);
    }
}
