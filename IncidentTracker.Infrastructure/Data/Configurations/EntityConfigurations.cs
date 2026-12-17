using IncidentTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentTracker.Infrastructure.Data.Configurations;

// Every relationship that could create several cascade paths on SQL Server is Restrict:
// tickets, users and catalog entries are never deleted implicitly.

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> b)
    {
        b.ToTable("Tickets");
        b.Property(t => t.Titulo).HasMaxLength(200).IsRequired();
        b.Property(t => t.Descripcion).HasMaxLength(4000).IsRequired();
        b.Property(t => t.NotasInternas).HasMaxLength(4000);
        b.Property(t => t.SolucionAplicada).HasMaxLength(4000);
        b.Property(t => t.HashProblema).HasMaxLength(64);

        b.HasOne(t => t.UsuarioCreador).WithMany(u => u.TicketsCreados)
            .HasForeignKey(t => t.UsuarioCreadorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(t => t.UsuarioAsignado).WithMany(u => u.TicketsAsignados)
            .HasForeignKey(t => t.UsuarioAsignadoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(t => t.CatalogoServicio).WithMany(c => c.Tickets)
            .HasForeignKey(t => t.CatalogoServicioId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(t => t.ArticulosRelacionados).WithMany(a => a.TicketsRelacionados)
            .UsingEntity(j => j.ToTable("TicketsArticulosBDC"));

        b.HasIndex(t => t.HashProblema);
        b.HasIndex(t => new { t.Estado, t.FechaVencimientoSLA });
        b.HasIndex(t => t.UsuarioCreadorId);
        b.HasIndex(t => t.UsuarioAsignadoId);
    }
}

internal sealed class HistorialTicketConfiguration : IEntityTypeConfiguration<HistorialTicket>
{
    public void Configure(EntityTypeBuilder<HistorialTicket> b)
    {
        b.ToTable("HistorialTickets");
        b.Property(h => h.Descripcion).HasMaxLength(1000).IsRequired();
        b.Property(h => h.ValorAnterior).HasMaxLength(4000);
        b.Property(h => h.ValorNuevo).HasMaxLength(4000);

        b.HasOne(h => h.Ticket).WithMany(t => t.Historial)
            .HasForeignKey(h => h.TicketId).OnDelete(DeleteBehavior.Cascade);
        // Null UsuarioId = an action performed by the system.
        b.HasOne(h => h.Usuario).WithMany()
            .HasForeignKey(h => h.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(h => h.TicketId);
    }
}

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("Usuarios");
        b.Property(u => u.IdentityUserId).HasMaxLength(450).IsRequired();
        b.Property(u => u.Nombres).HasMaxLength(100).IsRequired();
        b.Property(u => u.Apellidos).HasMaxLength(100).IsRequired();
        b.Property(u => u.Email).HasMaxLength(256).IsRequired();
        b.Property(u => u.Telefono).HasMaxLength(30);
        b.Property(u => u.Departamento).HasMaxLength(100);
        b.Property(u => u.Cargo).HasMaxLength(100);

        b.HasIndex(u => u.IdentityUserId).IsUnique();
        b.HasIndex(u => u.Email);
    }
}

internal sealed class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> b)
    {
        b.ToTable("RolesDominio");
        b.Property(r => r.Nombre).HasMaxLength(100).IsRequired();
        b.Property(r => r.Descripcion).HasMaxLength(500).IsRequired();
        b.HasIndex(r => r.Nombre).IsUnique();
    }
}

internal sealed class UsuarioRolConfiguration : IEntityTypeConfiguration<UsuarioRol>
{
    public void Configure(EntityTypeBuilder<UsuarioRol> b)
    {
        b.ToTable("UsuarioRoles");
        b.HasKey(ur => new { ur.UsuarioId, ur.RolId });
        b.HasOne(ur => ur.Usuario).WithMany(u => u.UsuarioRoles)
            .HasForeignKey(ur => ur.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(ur => ur.Rol).WithMany(r => r.UsuarioRoles)
            .HasForeignKey(ur => ur.RolId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SlaConfiguration : IEntityTypeConfiguration<SLA>
{
    public void Configure(EntityTypeBuilder<SLA> b)
    {
        b.ToTable("SLAs");
        b.Property(s => s.Nombre).HasMaxLength(100).IsRequired();
        b.Property(s => s.Descripcion).HasMaxLength(500).IsRequired();
        b.HasIndex(s => s.Nombre).IsUnique();
    }
}

internal sealed class CatalogoServicioConfiguration : IEntityTypeConfiguration<CatalogoServicio>
{
    public void Configure(EntityTypeBuilder<CatalogoServicio> b)
    {
        b.ToTable("CatalogosServicio");
        b.Property(c => c.Nombre).HasMaxLength(150).IsRequired();
        b.Property(c => c.Descripcion).HasMaxLength(1000).IsRequired();
        b.Property(c => c.Area).HasMaxLength(100).IsRequired();

        b.HasOne(c => c.Responsable).WithMany()
            .HasForeignKey(c => c.ResponsableId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(c => c.SLA).WithMany(s => s.CatalogosServicio)
            .HasForeignKey(c => c.SLAId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(c => c.Nombre).IsUnique();
    }
}

internal sealed class ArticuloBdcConfiguration : IEntityTypeConfiguration<ArticuloBDC>
{
    public void Configure(EntityTypeBuilder<ArticuloBDC> b)
    {
        b.ToTable("ArticulosBDC");
        b.Property(a => a.Titulo).HasMaxLength(200).IsRequired();
        b.Property(a => a.Contenido).IsRequired();
        b.Property(a => a.PalabrasClave).HasMaxLength(500).IsRequired();
        b.Property(a => a.Categoria).HasMaxLength(100).IsRequired();
        b.HasOne(a => a.Autor).WithMany()
            .HasForeignKey(a => a.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class NotificacionConfiguration : IEntityTypeConfiguration<Notificacion>
{
    public void Configure(EntityTypeBuilder<Notificacion> b)
    {
        b.ToTable("Notificaciones");
        b.Property(n => n.Mensaje).HasMaxLength(500).IsRequired();
        b.HasOne(n => n.Usuario).WithMany()
            .HasForeignKey(n => n.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(n => n.Ticket).WithMany()
            .HasForeignKey(n => n.TicketId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(n => new { n.UsuarioId, n.Leida });
    }
}

internal sealed class ComentarioTicketConfiguration : IEntityTypeConfiguration<ComentarioTicket>
{
    public void Configure(EntityTypeBuilder<ComentarioTicket> b)
    {
        b.ToTable("ComentariosTicket");
        b.Property(c => c.Texto).HasMaxLength(2000).IsRequired();

        b.HasOne(c => c.Ticket).WithMany().HasForeignKey(c => c.TicketId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(c => c.TicketId);
    }
}

internal sealed class CalificacionArticuloConfiguration : IEntityTypeConfiguration<CalificacionArticulo>
{
    public void Configure(EntityTypeBuilder<CalificacionArticulo> b)
    {
        b.ToTable("CalificacionesArticulo");
        b.HasOne(c => c.Articulo).WithMany()
            .HasForeignKey(c => c.ArticuloId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(c => c.Usuario).WithMany()
            .HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        // One rating per user and article.
        b.HasIndex(c => new { c.ArticuloId, c.UsuarioId }).IsUnique();
    }
}

internal sealed class AdjuntoTicketConfiguration : IEntityTypeConfiguration<AdjuntoTicket>
{
    public void Configure(EntityTypeBuilder<AdjuntoTicket> b)
    {
        b.ToTable("AdjuntosTicket");
        b.Property(a => a.NombreArchivo).HasMaxLength(150).IsRequired();
        b.Property(a => a.TipoContenido).HasMaxLength(100).IsRequired();
        b.Property(a => a.Contenido).IsRequired();
        b.Property(a => a.ClaveAlmacen).HasMaxLength(100);
        b.HasOne(a => a.Ticket).WithMany(t => t.Adjuntos)
            .HasForeignKey(a => a.TicketId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(a => a.SubidoPor).WithMany()
            .HasForeignKey(a => a.SubidoPorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Comentario).WithMany()
            .HasForeignKey(a => a.ComentarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => a.TicketId);
        b.HasIndex(a => a.ComentarioId);
    }
}

internal sealed class ClaveDeProteccionConfiguration : IEntityTypeConfiguration<ClaveDeProteccion>
{
    public void Configure(EntityTypeBuilder<ClaveDeProteccion> b)
    {
        b.ToTable("ClavesProteccion");
        b.Property(c => c.NombreAmigable).HasMaxLength(200).IsRequired();
        b.Property(c => c.Xml).IsRequired();
    }
}
