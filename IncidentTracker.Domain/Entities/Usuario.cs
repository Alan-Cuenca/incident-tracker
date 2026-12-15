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
    /// <summary>Notify the user about new comments on their tickets.</summary>
    public bool NotificarComentarios { get; set; } = true;
    
    // Relaciones
    public List<UsuarioRol> UsuarioRoles { get; set; } = new();
    public List<Ticket> TicketsCreados { get; set; } = new();
    public List<Ticket> TicketsAsignados { get; set; } = new();
}