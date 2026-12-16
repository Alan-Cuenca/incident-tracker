using static Microsoft.Playwright.Assertions;
using Microsoft.Playwright;

namespace IncidentTracker.E2E.Tests;

[Collection(AppCollection.Name)]
public class SideMenuTests(AppFixture app)
{
    [E2EFact]
    public async Task ClickingAnEmptyPartOfTheSideMenu_DoesNotMoveIt()
    {
        var page = await app.NewPersonAsync();
        await page.LoginDemoAsync("usuario");
        await page.OpenAsync("/preferencias");
        var cuenta = page.Locator(".nav-footer");
        await Expect(cuenta).ToBeVisibleAsync();
        var antes = (await cuenta.BoundingBoxAsync())!.Y;

        // The free space between the links and the account block.
        var enlaces = page.Locator(".nav-scrollable nav");
        var alto = (await enlaces.BoundingBoxAsync())!.Height;
        await enlaces.ClickAsync(new() { Position = new Position { X = 100, Y = alto - 5 } });

        await page.WaitForTimeoutAsync(300);
        Assert.Equal(antes, (await cuenta.BoundingBoxAsync())!.Y);
    }
}
