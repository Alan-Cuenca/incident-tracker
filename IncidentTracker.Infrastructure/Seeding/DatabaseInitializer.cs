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

    // Title, category, keywords, content (public)
    private static readonly (string Titulo, string Categoria, string Claves, string Contenido)[] Articulos =
    [
        ("Restablecer la contraseña institucional", "Cuentas y accesos", "contraseña clave acceso bloqueada cuenta",
         "1. Entra al portal de autoservicio y elige «Olvidé mi contraseña».\n2. Confirma tu identidad con el código enviado a tu correo alterno.\n3. Elige una contraseña nueva de al menos 10 caracteres.\n\nSi la cuenta sigue bloqueada tras 15 minutos, abre un ticket en «Cuentas y accesos»."),
        ("Sin conexión Wi-Fi: primeros pasos", "Red e Internet", "wifi red internet conexion sin señal",
         "1. Comprueba que el Wi-Fi esté activado y que elegiste la red institucional.\n2. Olvida la red y vuelve a conectarte con tus credenciales.\n3. Prueba en otro punto del edificio.\n4. Si afecta a varias personas a la vez, abre un ticket con prioridad Alta indicando el lugar."),
        ("Conectarse a la VPN desde casa", "Red e Internet", "vpn remoto acceso casa teletrabajo",
         "1. Instala el cliente VPN desde el portal de software.\n2. Inicia sesión con tu correo institucional.\n3. Elige el perfil «Corporativo» y conecta.\n\nSi aparece un error de certificado, comprueba que la fecha y hora del equipo sean correctas."),
        ("La impresora no imprime", "Equipos y laboratorios", "impresora imprimir cola atasco papel",
         "1. Revisa que tenga papel y que no haya atascos.\n2. Cancela los trabajos atascados en la cola de impresión.\n3. Apaga la impresora 30 segundos y vuelve a encenderla.\n4. Si el problema continúa, abre un ticket indicando el modelo y la ubicación.")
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
        {
            await SeedServiciosAsync(admin, ct);
            await SeedArticulosAsync(admin, ct);
        }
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

    private async Task SeedArticulosAsync(Usuario autor, CancellationToken ct)
    {
        var existentes = await db.ArticulosBDC.Select(a => a.Titulo).ToListAsync(ct);
        foreach (var a in Articulos.Where(a => !existentes.Contains(a.Titulo)))
        {
            db.ArticulosBDC.Add(new ArticuloBDC
            {
                Titulo = a.Titulo,
                Categoria = a.Categoria,
                PalabrasClave = a.Claves,
                Contenido = a.Contenido,
                AutorId = autor.Id,
                EsPublico = true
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
