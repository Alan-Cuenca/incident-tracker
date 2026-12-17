using System.Security.Claims;
using IncidentTracker.Application;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Infrastructure;
using IncidentTracker.Infrastructure.Almacenamiento;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Email;
using IncidentTracker.Infrastructure.Seeding;
using IncidentTracker.Web.Components;
using IncidentTracker.Web.Components.Account;
using IncidentTracker.Web.Services;
using IncidentTracker.Domain.Exceptions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;

namespace IncidentTracker.Web;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();

        // Interface language: Spanish unless the language selector left a cookie (see Textos). The browser's
        // Accept-Language is deliberately ignored.
        builder.Services.AddLocalization();
        builder.Services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(Textos.Idiomas[0])
                .AddSupportedCultures(Textos.Idiomas)
                .AddSupportedUICultures(Textos.Idiomas);
            options.RequestCultureProviders = [new CookieRequestCultureProvider()];
        });

        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddScoped<IdentityUserAccessor>();
        builder.Services.AddScoped<IdentityRedirectManager>();
        builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = IdentityConstants.ApplicationScheme;
                options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            })
            .AddIdentityCookies();

        // Persistence (EF Core + repositories) and the application services.
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddApplication();
        // Business hours for the SLAs that only count working time (section "BusinessHours"; defaults: Mon-Fri 08:00-17:00, UTC-5).
        builder.Services.AddSingleton<IHorarioLaboral>(new HorarioLaboral(
            builder.Configuration.GetSection("BusinessHours").Get<HorarioLaboralOptions>()));
        builder.Services.AddDatabaseDeveloperPageExceptionFilter();

        // Confirming the address needs a mailbox that works, so it is on by default only when SMTP is configured
        // (section "Email"); Identity:RequireConfirmedAccount overrides that either way.
        var smtpConfigurado = builder.Configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>()?.Habilitado ?? false;
        var requireConfirmedAccount = builder.Configuration.GetValue("Identity:RequireConfirmedAccount", smtpConfigurado);
        builder.Services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = requireConfirmedAccount;
                Seguridad.ConfigurarCuentas(options);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<ErroresDeIdentidad>();

        // Real e-mail when SMTP is configured; otherwise the development sender that shows the link on screen.
        if (smtpConfigurado)
        {
            builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityEmailSender>();
            builder.Services.AddHostedService<EmailDispatcherService>();
        }
        else
        {
            builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();
        }

        builder.Services.AddLimiteDeIntentos(builder.Configuration);
        builder.Services.AddClavesPersistentes(builder.Configuration);

        // Per-user helpers for the pages.
        builder.Services.AddScoped<CurrentUserService>();
        builder.Services.AddSingleton<UserNotificationHub>();
        builder.Services.AddSingleton<IncidentTracker.Application.Interfaces.IRealtimeNotifier>(sp => sp.GetRequiredService<UserNotificationHub>());
        builder.Services.AddScoped<ScopedServiceRunner>();
        builder.Services.AddScoped<AltaDeCuentas>();
        builder.Services.AddHostedService<SlaMonitorService>();
        builder.Services.AddHostedService<SondeoDeAvisosService>();

        var app = builder.Build();

        // Migrate + seed on startup in Development, or when Database:MigrateOnStartup is true (containers).
        var migrate = app.Configuration.GetValue("Database:MigrateOnStartup", app.Environment.IsDevelopment());
        if (migrate)
        {
            await using var scope = app.Services.CreateAsyncScope();

            // Instances started together must not migrate and seed at the same time: the first one does it, the others
            // wait and find it done. If the database does not exist yet there is nothing to lock (the first start).
            IAsyncDisposable? candado = null;
            try
            {
                candado = await scope.ServiceProvider.GetRequiredService<IBloqueoDistribuido>().AdquirirAsync("migraciones", TimeSpan.FromMinutes(5));
                if (candado is null)
                    app.Logger.LogWarning("Another instance has been migrating the database for over 5 minutes; going on without waiting");
            }
            catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException)
            {
                app.Logger.LogInformation("The migration lock is not available yet ({Mensaje}); the database is probably new", ex.Message);
            }

            await using (candado)
            {
                await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(applyMigrations: true);

                // A demo with tickets to look at (needs the demo accounts); only on a database that has none.
                if (app.Configuration.GetValue<bool>("Seed:CreateSampleData"))
                    await ActivatorUtilities.CreateInstance<DatosDeEjemplo>(scope.ServiceProvider).CrearAsync();
            }
        }

        // The external file store (if any) is checked now, so a wrong folder fails at startup and not at the first upload.
        if (app.Services.GetService<IAlmacenDeArchivos>() is IAlmacenVerificable verificable)
            await verificable.VerificarAsync();
        if (app.Services.GetService<IAlmacenDeArchivos>() is not null && app.Configuration.GetValue<bool>("Storage:MoveExistingOnStartup"))
        {
            await using var scope = app.Services.CreateAsyncScope();
            await ActivatorUtilities.CreateInstance<MovedorDeAdjuntos>(scope.ServiceProvider).MoverAsync();
        }

        app.UseCabecerasDeSeguridad();

        if (app.Environment.IsDevelopment())
        {
            app.UseMigrationsEndPoint();
        }
        else
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseRequestLocalization();

        app.UseStaticFiles();
        app.UseRateLimiter();
        app.UseAntiforgery();

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();

        // Language selector: remembers the choice in a cookie and goes back to the same page.
        app.MapGet("/idioma", (string? cultura, string? volver, HttpContext http) =>
        {
            if (Textos.Idiomas.Contains(cultura))
            {
                http.Response.Cookies.Append(
                    CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(cultura!)),
                    new CookieOptions { MaxAge = TimeSpan.FromDays(365), IsEssential = true, SameSite = SameSiteMode.Lax });
            }

            // Always inside the application: LocalRedirect refuses anything else.
            return Results.LocalRedirect("~/" + volver?.TrimStart('/', '\\'));
        });

        // Additional endpoints required by the Identity /Account Razor components.
        app.MapAdditionalIdentityEndpoints();

        // Attachment download. Always sent as a download (never rendered by the browser) and only to people who can see the ticket.
        app.MapGet("/tickets/{ticketId:int}/adjuntos/{adjuntoId:int}", async (
            int ticketId, int adjuntoId, ClaimsPrincipal user, HttpContext http,
            IUsuarioService usuarios, IAdjuntoService adjuntos) =>
        {
            var identityId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var actor = identityId is null ? null : await usuarios.GetByIdentityUserIdAsync(identityId);
            if (actor is not { EsActivo: true })
                return Results.NotFound();

            var archivo = await adjuntos.DescargarAsync(actor, ticketId, adjuntoId);
            if (archivo is null)
                return Results.NotFound();

            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(archivo.Contenido, archivo.TipoContenido, archivo.NombreArchivo);
        }).RequireAuthorization();

        // Report download (CSV). Same rule as the page: supervisors only.
        app.MapGet("/reportes/exportar", async (
            DateOnly desde, DateOnly hasta, ClaimsPrincipal user, HttpContext http,
            IUsuarioService usuarios, IReporteService reportes) =>
        {
            var identityId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var actor = identityId is null ? null : await usuarios.GetByIdentityUserIdAsync(identityId);
            if (actor is not { EsActivo: true })
                return Results.NotFound();

            try
            {
                var (inicio, fin) = ExportarReporte.Periodo(desde.ToDateTime(TimeOnly.MinValue), hasta.ToDateTime(TimeOnly.MinValue));
                var reporte = await reportes.GenerarAsync(actor, inicio, fin, ExportarReporte.Zona);
                http.Response.Headers.CacheControl = "no-store";
                return Results.File(ExportarReporte.Csv(reporte), "text/csv; charset=utf-8", ExportarReporte.NombreDeArchivo(desde, hasta));
            }
            catch (AccesoDenegadoException)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }
            catch (DomainException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization();

        await app.RunAsync();
    }
}
