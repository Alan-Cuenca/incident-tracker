namespace FISEI.GestionIncidentesHCI.Domain.Entities;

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
    
    // Relaciones
    public List<UsuarioRol> UsuarioRoles { get; set; } = new();
    public List<Ticket> TicketsCreados { get; set; } = new();
    public List<Ticket> TicketsAsignados { get; set; } = new();
}