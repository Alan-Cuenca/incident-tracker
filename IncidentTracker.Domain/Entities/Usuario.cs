using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Domain.Entities;

public class Usuario
{
    public int Id { get; set; }
    public string IdentityUserId { get; set; } = string.Empty; // Vincula con Identity
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public bool EsActivo { get; set; } = true;
    public int CargaTrabajoActual { get; set; } = 0; // Para distribución equitativa
    public DateTime? UltimaAsignacion { get; set; } // Para Round Robin
    /// <summary>Also e-mail the user's notifications (when the server has e-mail configured).</summary>
    public bool NotificarPorCorreo { get; set; } = true;
    /// <summary>Kinds of notice the user switched off in the application (only the optional ones can be).</summary>
    public CategoriaNotificacion SinAviso { get; set; }
    /// <summary>Kinds of notice the user does not want a copy of by e-mail.</summary>
    public CategoriaNotificacion SinCorreo { get; set; }

    /// <summary>Whether a notice of this kind is shown to the user in the application.</summary>
    public bool QuiereAviso(CategoriaNotificacion categoria) =>
        CategoriasNotificacion.Obligatorias.HasFlag(categoria) || !SinAviso.HasFlag(categoria);

    /// <summary>Whether a notice of this kind is also e-mailed to the user.</summary>
    public bool QuiereCorreo(CategoriaNotificacion categoria) =>
        NotificarPorCorreo && !SinCorreo.HasFlag(categoria);
    
    // Relaciones
    public List<UsuarioRol> UsuarioRoles { get; set; } = new();
    public List<Ticket> TicketsCreados { get; set; } = new();
    public List<Ticket> TicketsAsignados { get; set; } = new();
}