using IncidentTracker.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Tests;

/// <summary>
/// A throw-away in-memory SQLite database with the real model. Each test gets its own;
/// <see cref="NewContext"/> returns a fresh context on the same data so tests can
/// tell "saved" apart from "still in the change tracker".
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public TestDb()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public ApplicationDbContext NewContext() => new(_options);

    // ---------- Seed helpers ----------

    private int _seq;

    public Rol AddRolSoporte(ApplicationDbContext db, NivelSoporte nivel, bool activo = true)
    {
        var rol = new Rol
        {
            Nombre = $"Soporte {nivel} {++_seq}",
            Descripcion = "test",
            Tipo = TipoRol.SoporteTecnico,
            NivelSoporte = nivel,
            EsActivo = activo
        };
        db.RolesDominio.Add(rol);
        db.SaveChanges();
        return rol;
    }

    public Usuario AddUsuario(ApplicationDbContext db, string nombre = "Ana", Rol? rol = null,
        int carga = 0, DateTime? ultimaAsignacion = null, bool activo = true)
    {
        var n = ++_seq;
        var usuario = new Usuario
        {
            IdentityUserId = $"identity-{n}",
            Nombres = nombre,
            Apellidos = $"Test{n}",
            Email = $"{nombre.ToLowerInvariant()}{n}@test.local",
            CargaTrabajoActual = carga,
            UltimaAsignacion = ultimaAsignacion,
            EsActivo = activo
        };
        if (rol is not null)
            usuario.UsuarioRoles.Add(new UsuarioRol { Rol = rol });
        db.Usuarios.Add(usuario);
        db.SaveChanges();
        return usuario;
    }

    public CatalogoServicio AddCatalogo(ApplicationDbContext db, Usuario responsable, int horasSla = 24)
    {
        var sla = new SLA { Nombre = $"SLA {++_seq}", Descripcion = "test", TiempoResolucionHoras = horasSla, TiempoRespuestaHoras = 1 };
        var catalogo = new CatalogoServicio
        {
            Nombre = $"Servicio {++_seq}",
            Descripcion = "test",
            Area = "TI",
            Responsable = responsable,
            SLA = sla
        };
        db.CatalogosServicio.Add(catalogo);
        db.SaveChanges();
        return catalogo;
    }

    public Ticket AddTicket(ApplicationDbContext db, Usuario creador, CatalogoServicio catalogo,
        EstadoTicket estado = EstadoTicket.Nuevo, Usuario? asignado = null, DateTime? venceSla = null,
        string? hash = null, bool recurrente = false)
    {
        var ticket = new Ticket
        {
            Titulo = $"Ticket {++_seq}",
            Descripcion = "descripcion",
            UsuarioCreador = creador,
            CatalogoServicio = catalogo,
            UsuarioAsignado = asignado,
            Estado = estado,
            FechaVencimientoSLA = venceSla,
            HashProblema = hash,
            EsRecurrente = recurrente
        };
        db.Tickets.Add(ticket);
        db.SaveChanges();
        return ticket;
    }

    public void Dispose() => _connection.Dispose();
}
