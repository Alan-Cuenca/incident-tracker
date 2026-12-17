using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Identity;
using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web;

/// <summary>The web app's protections: account policy, request limit, cookie keys and response headers.</summary>
public static class Seguridad
{
    public const int LongitudMinimaContrasena = 10;
    public const int IntentosAntesDeBloquear = 5;
    public static readonly TimeSpan DuracionDelBloqueo = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Whether anybody may create their own account ("Identity:AllowRegistration", on by default). When it is off,
    /// an administrator creates the accounts.
    /// </summary>
    public static bool RegistroAbierto(this IConfiguration configuration) =>
        configuration.GetValue("Identity:AllowRegistration", true);

    public static void ConfigurarCuentas(IdentityOptions options)
    {
        options.Password.RequiredLength = LongitudMinimaContrasena;
        options.Lockout.MaxFailedAccessAttempts = IntentosAntesDeBloquear;
        options.Lockout.DefaultLockoutTimeSpan = DuracionDelBloqueo;
    }

    /// <summary>
    /// Limits the account forms (sign in, register, password recovery…) per client address, which the per-account
    /// lockout does not cover: many accounts tried in turn, or e-mails requested over and over.
    /// Setting "Security:AccountRequestsPerMinute", 30 by default.
    /// </summary>
    public static IServiceCollection AddLimiteDeIntentos(this IServiceCollection services, IConfiguration configuration)
    {
        var porMinuto = configuration.GetValue("Security:AccountRequestsPerMinute", 30);

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                EsFormularioDeCuenta(http.Request)
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1) })
                    : RateLimitPartition.GetNoLimiter(string.Empty));
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await context.HttpContext.Response.WriteAsync(T("Demasiados intentos. Espera un minuto y vuelve a intentarlo."), ct);
            };
        });
    }

    private static bool EsFormularioDeCuenta(HttpRequest request) =>
        HttpMethods.IsPost(request.Method)
        && request.Path.StartsWithSegments("/Account")
        && !request.Path.StartsWithSegments("/Account/Logout");

    /// <summary>
    /// Keeps the keys that protect cookies and antiforgery tokens in "DataProtection:KeysPath". A container loses
    /// them when it is recreated, which signs everybody out; without the setting the framework's default is used.
    /// </summary>
    public static void AddClavesPersistentes(this IServiceCollection services, IConfiguration configuration)
    {
        // "Database": the keys live in the database, shared by every instance. Otherwise in a folder, if there is one.
        if (string.Equals(configuration["DataProtection:Store"], "Database", StringComparison.OrdinalIgnoreCase))
        {
            services.AddDataProtection().SetApplicationName("IncidentTracker");
            services.AddOptions<KeyManagementOptions>().Configure<IServiceScopeFactory>(
                (opciones, scopes) => opciones.XmlRepository = new Services.RepositorioDeClavesEnBaseDeDatos(scopes));
            return;
        }

        var ruta = configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(ruta))
            services.AddDataProtection()
                .SetApplicationName("IncidentTracker")
                .PersistKeysToFileSystem(new DirectoryInfo(ruta));
    }

    /// <summary>Response headers that tell the browser what this app never does.</summary>
    public static void UseCabecerasDeSeguridad(this WebApplication app)
    {
        var desarrollo = app.Environment.IsDevelopment();

        // Scripts only from this site (no inline ones). Styles may be inline: the progress bars use them.
        // "form-action" would have to list an external login provider if one is ever added.
        var politica = string.Join("; ",
            "default-src 'self'",
            "script-src 'self'",
            "style-src 'self' 'unsafe-inline'",
            "img-src 'self' data:",
            // The development tools' hot reload talks to another port.
            desarrollo ? "connect-src 'self' ws://localhost:* wss://localhost:*" : "connect-src 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            "form-action 'self'",
            "frame-ancestors 'none'");

        app.Use((http, next) =>
        {
            http.Response.OnStarting(() =>
            {
                var headers = http.Response.Headers;
                // The developer exception page needs inline script.
                if (!desarrollo || http.Response.StatusCode < 500)
                    headers.ContentSecurityPolicy = politica;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "same-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
                return Task.CompletedTask;
            });
            return next(http);
        });
    }
}
