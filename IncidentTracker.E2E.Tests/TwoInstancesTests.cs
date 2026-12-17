using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace IncidentTracker.E2E.Tests;

/// <summary>Two copies of the app on one database, as a server with several instances runs them.</summary>
public class TwoInstancesTests
{
    [E2EFact]
    public async Task TwoInstancesStartedTogether_ShareTheSessionAndTheLiveNotices()
    {
        // The database is created first, as the server setup does; both copies then start at once and migrate and seed it.
        var propia = new AppFixture { ConSegundaInstancia = true, CrearBaseDeDatosVacia = true };
        propia.Settings["DataProtection__Store"] = "Database"; // keys in the database: no shared folder
        propia.Settings["Realtime__PollSeconds"] = "1";
        try
        {
            await propia.InitializeAsync();
            var a = propia.BaseUrl;
            var b = propia.SegundaUrl;
            Assert.NotEqual(a, b);

            // The requester signs in on the first copy and opens a ticket there.
            var usuario = await propia.NewPersonAsync();
            await usuario.LoginDemoAsync("usuario");
            await usuario.OpenAsync("/tickets/nuevo");
            await usuario.GetByLabel("Servicio").SelectOptionAsync(new SelectOptionValue { Label = "Red e Internet" });
            await usuario.GetByLabel("Título").FillAsync("Aviso entre instancias");
            await usuario.GetByLabel("Descripción").FillAsync("Descripción de prueba del ticket.");
            await usuario.ClickUntilAsync(
                usuario.GetByRole(AriaRole.Button, new() { Name = "Crear ticket" }),
                () => usuario.WaitForURLAsync(new Regex(@"/tickets/\d+$"), new() { Timeout = 6000 }));
            var id = usuario.TicketId();
            await usuario.OpenAsync("/notificaciones");
            await Expect(usuario.Locator(".nav-count")).ToHaveCountAsync(0);

            // Their cookie, made by the first copy, is accepted by the second (same keys, from the database).
            var enLaSegunda = await usuario.Context.NewPageAsync();
            await enLaSegunda.GotoAsync($"{b}/tickets/{id}");
            await Expect(enLaSegunda.GetByText("Aviso entre instancias").First).ToBeVisibleAsync();
            Assert.DoesNotContain("/Account/Login", enLaSegunda.Url);
            await enLaSegunda.CloseAsync();

            // The keys are really in the database (this machine would otherwise share the default folder of its user),
            // and there is a single set of them, not one per copy.
            await using (var conn = new Microsoft.Data.SqlClient.SqlConnection(propia.ConnectionString))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM ClavesProteccion";
                Assert.Equal(1, (int)(await cmd.ExecuteScalarAsync())!);
            }

            // A technician works on the second copy and comments: the requester, on the first one, is told live.
            var contexto = await propia.Browser!.NewContextAsync(new BrowserNewContextOptions { Locale = "es-EC", BaseURL = b });
            var tecnico = await contexto.NewPageAsync();
            tecnico.SetDefaultTimeout(15_000);
            await tecnico.LoginDemoAsync("tecnico1");
            await tecnico.OpenAsync($"/tickets/{id}");
            await tecnico.GetByLabel("Agregar un comentario").FillAsync("Revisando desde la otra instancia");
            await tecnico.ClickUntilAsync(
                tecnico.GetByRole(AriaRole.Button, new() { Name = "Comentar", Exact = true }),
                () => Expect(tecnico.GetByText("Comentario agregado.")).ToBeVisibleAsync(new() { Timeout = 3000 }));

            // No reload on the requester's side: the badge of the side menu changes by itself.
            await Expect(usuario.Locator(".nav-count")).ToHaveTextAsync("1", new() { Timeout = 15_000 });
        }
        finally
        {
            await propia.DisposeAsync();
        }
    }
}
