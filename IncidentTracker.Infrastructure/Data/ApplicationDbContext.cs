using IncidentTracker.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<HistorialTicket> HistorialTickets => Set<HistorialTicket>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> RolesDominio => Set<Rol>();
    public DbSet<UsuarioRol> UsuarioRoles => Set<UsuarioRol>();
    public DbSet<SLA> SLAs => Set<SLA>();
    public DbSet<CatalogoServicio> CatalogosServicio => Set<CatalogoServicio>();
    public DbSet<ArticuloBDC> ArticulosBDC => Set<ArticuloBDC>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<ComentarioTicket> ComentariosTicket => Set<ComentarioTicket>();
    public DbSet<CalificacionArticulo> CalificacionesArticulo => Set<CalificacionArticulo>();
    public DbSet<AdjuntoTicket> AdjuntosTicket => Set<AdjuntoTicket>();
    public DbSet<ClaveDeProteccion> ClavesProteccion => Set<ClaveDeProteccion>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
