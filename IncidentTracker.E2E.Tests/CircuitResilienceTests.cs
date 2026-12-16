using static Microsoft.Playwright.Assertions;
using Microsoft.Playwright;

namespace IncidentTracker.E2E.Tests;

/// <summary>
/// Blazor inserts its content before whatever node followed each root component when it attached. Browser
/// add-ons rewrite the blank text nodes of a page; when one of those was that node, the first render failed
/// ("error applying batch") and left the app unusable.
/// </summary>
[Collection(AppCollection.Name)]
public class CircuitResilienceTests(AppFixture app)
{
    // Removes every blank text node just before Blazor applies its first render batch.
    private const string BlankTextRemover = """
        const Native = window.WebSocket;
        window.WebSocket = class extends Native {
            constructor(...args) {
                super(...args);
                let done = false;
                this.addEventListener('message', e => {
                    if (done || typeof e.data === 'string') return;
                    if (!new TextDecoder().decode(e.data).includes('JS.RenderBatch')) return;
                    done = true;
                    for (const root of [document.head, document.body]) {
                        [...root.childNodes]
                            .filter(n => n.nodeType === Node.TEXT_NODE && !n.textContent.trim())
                            .forEach(n => n.remove());
                    }
                    window.blankTextRemoved = true;
                });
            }
        };
        """;

    [E2EFact]
    public async Task AppStillRenders_WhenBlankTextNodesDisappearBeforeTheFirstRender()
    {
        var page = await app.NewPersonAsync();
        await page.LoginDemoAsync("usuario");

        var errores = new List<string>();
        page.Console += (_, m) => { if (m.Type == "error" && m.Text.Contains("batch")) errores.Add(m.Text); };
        await page.AddInitScriptAsync(BlankTextRemover);

        await page.GotoAsync("/preferencias");

        await page.WaitForFunctionAsync("() => window.blankTextRemoved === true");
        await page.WaitForTimeoutAsync(1500);
        Assert.Empty(errores);
        await Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Guardar" })).ToBeVisibleAsync();
    }
}
