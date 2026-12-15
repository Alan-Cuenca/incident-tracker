using IncidentTracker.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Seeding;

/// <summary>Applies migrations and seeds reference data. Safe to run on every startup (idempotent).</summary>
public sealed class DatabaseInitializer(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IOptions<SeedOptions> options,
    ILogger<DatabaseInitializer> logger)
{
    private readonly SeedOptions _options = options.Value;

    // Name, description, tipo, level, can assign, can escalate
    private static readonly (string Nombre, string Descripcion, TipoRol Tipo, NivelSoporte? Nivel, bool Asigna, bool Escala)[] Roles =
    [
        ("Solicitante", "Persona que reporta incidentes", TipoRol.Solicitante, null, false, false),
        ("Técnico (nivel 1)", "Primer nivel de soporte", TipoRol.SoporteTecnico, NivelSoporte.Tecnico, false, true),
        ("Experto (nivel 2)", "Segundo nivel de soporte", TipoRol.SoporteTecnico, NivelSoporte.Experto, false, true),
        ("Proveedor (nivel 3)", "Soporte externo del proveedor", TipoRol.SoporteTecnico, NivelSoporte.Proveedor, false, false),
        ("SPOC", "Punto único de contacto: asigna y escala tickets", TipoRol.SPOC, null, true, true),
        ("Administrador", "Administración del sistema", TipoRol.Administrador, null, true, true),
    ];

    private static readonly (string Nombre, string Descripcion, int Respuesta, int Resolucion, PrioridadTicket Prioridad)[] Slas =
    [
        ("Urgente", "Servicio detenido para muchas personas", 1, 2, PrioridadTicket.Urgente),
        ("Crítico", "Servicio esencial degradado", 1, 4, PrioridadTicket.Critica),
        ("Alto", "Afecta el trabajo de un grupo", 2, 8, PrioridadTicket.Alta),
        ("Estándar", "Afecta a una persona, con alternativa", 4, 24, PrioridadTicket.Media),
        ("Bajo", "Consulta o mejora", 8, 72, PrioridadTicket.Baja),
    ];

    // Name, description, area, SLA name
    private static readonly (string Nombre, string Descripcion, string Area, string Sla)[] Servicios =
    [
        ("Red e Internet", "Conectividad cableada, Wi-Fi y VPN", "Infraestructura", "Alto"),
        ("Correo institucional", "Buzones, listas de distribución y acceso", "Comunicaciones", "Estándar"),
        ("Software y licencias", "Instalación, licencias y fallos de aplicaciones", "Aplicaciones", "Estándar"),
        ("Equipos y laboratorios", "Computadores, proyectores e impresoras", "Soporte en sitio", "Alto"),
        ("Cuentas y accesos", "Contraseñas, permisos y cuentas bloqueadas", "Seguridad", "Crítico"),
    ];

    // Email local part, names, role
    private static readonly (string Local, string Nombres, string Apellidos, string Rol)[] UsuariosDemo =
    [
        ("spoc", "Sara", "Punto", "SPOC"),
        ("tecnico1", "Tomás", "Nivel1", "Técnico (nivel 1)"),
        ("tecnico2", "Teresa", "Nivel1", "Técnico (nivel 1)"),
        ("experto", "Emilio", "Nivel2", "Experto (nivel 2)"),
        ("proveedor", "Paula", "Nivel3", "Proveedor (nivel 3)"),
        ("usuario", "Ulises", "Solicitante", "Solicitante"),
    ];

    public const string DemoEmailDomain = "incidenttracker.test";

    public async Task InitializeAsync(bool applyMigrations, CancellationToken ct = default)
    {
        if (applyMigrations)
        {
            logger.LogInformation("Applying database migrations");
            await db.Database.MigrateAsync(ct);
        }

        await SeedRolesAsync(ct);
        await SeedSlasAsync(ct);

        var admin = await SeedAdminAsync(ct);
        if (_options.CreateDemoUsers)
            await SeedDemoUsersAsync(ct);

        if (admin is not null)
            await SeedServiciosAsync(admin, ct);
        else
            logger.LogInformation("No admin account configured: the service catalog was not seeded");
    }

    private async Task SeedRolesAsync(CancellationToken ct)
    {
        var existentes = await db.RolesDominio.Select(r => r.Nombre).ToListAsync(ct);
        foreach (var r in Roles.Where(r => !existentes.Contains(r.Nombre)))
        {
            db.RolesDominio.Add(new Rol
            {
                Nombre = r.Nombre,
                Descripcion = r.Descripcion,
                Tipo = r.Tipo,
                NivelSoporte = r.Nivel,
                PuedeAsignarTickets = r.Asigna,
                PuedeEscalarTickets = r.Escala
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSlasAsync(CancellationToken ct)
    {
        var existentes = await db.SLAs.Select(s => s.Nombre).ToListAsync(ct);
        foreach (var s in Slas.Where(s => !existentes.Contains(s.Nombre)))
        {
            db.SLAs.Add(new SLA
            {
                Nombre = s.Nombre,
                Descripcion = s.Descripcion,
                TiempoRespuestaHoras = s.Respuesta,
                TiempoResolucionHoras = s.Resolucion,
                PrioridadAplicable = s.Prioridad
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<Usuario?> SeedAdminAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.AdminEmail) || string.IsNullOrWhiteSpace(_options.AdminPassword))
            return null;

        return await EnsureUserAsync(_options.AdminEmail, _options.AdminPassword, "Administrador", "Sistema", "Administrador", ct);
    }

    private async Task SeedDemoUsersAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.DemoPassword))
        {
            logger.LogWarning("Seed:CreateDemoUsers is on but Seed:DemoPassword is empty: demo users skipped");
            return;
        }

        foreach (var u in UsuariosDemo)
            await EnsureUserAsync($"{u.Local}@{DemoEmailDomain}", _options.DemoPassword, u.Nombres, u.Apellidos, u.Rol, ct);
    }

    private async Task SeedServiciosAsync(Usuario responsable, CancellationToken ct)
    {
        var existentes = await db.CatalogosServicio.Select(c => c.Nombre).ToListAsync(ct);
        var slas = await db.SLAs.ToDictionaryAsync(s => s.Nombre, ct);

        foreach (var s in Servicios.Where(s => !existentes.Contains(s.Nombre)))
        {
            db.CatalogosServicio.Add(new CatalogoServicio
            {
                Nombre = s.Nombre,
                Descripcion = s.Descripcion,
                Area = s.Area,
                ResponsableId = responsable.Id,
                SLAId = slas[s.Sla].Id
            });
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Creates (or finds) the login account, its domain user and its role.</summary>
    private async Task<Usuario?> EnsureUserAsync(string email, string password, string nombres, string apellidos,
        string rolNombre, CancellationToken ct)
    {
        var identity = await userManager.FindByEmailAsync(email);
        if (identity is null)
        {
            identity = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
            var result = await userManager.CreateAsync(identity, password);
            if (!result.Succeeded)
            {
                logger.LogError("Could not create seed account {Email}: {Errors}", email,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return null;
            }
        }

        var usuario = await db.Usuarios.Include(u => u.UsuarioRoles).FirstOrDefaultAsync(u => u.IdentityUserId == identity.Id, ct);
        if (usuario is null)
        {
            usuario = new Usuario
            {
                IdentityUserId = identity.Id,
                Nombres = nombres,
                Apellidos = apellidos,
                Email = email
            };
            db.Usuarios.Add(usuario);
        }

        var rol = await db.RolesDominio.SingleAsync(r => r.Nombre == rolNombre, ct);
        if (usuario.UsuarioRoles.All(ur => ur.RolId != rol.Id))
            usuario.UsuarioRoles.Add(new UsuarioRol { Rol = rol });

        await db.SaveChangesAsync(ct);
        return usuario;
    }
}
