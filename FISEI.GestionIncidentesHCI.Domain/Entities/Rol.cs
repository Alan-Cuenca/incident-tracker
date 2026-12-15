namespace FISEI.GestionIncidentesHCI.Domain.Entities;

public class Rol
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public TipoRol Tipo { get; set; }
    public NivelSoporte? NivelSoporte { get; set; } // Solo para roles de soporte técnico
    public bool PuedeAsignarTickets { get; set; } = false; // SPOC
    public bool PuedeEscalarTickets { get; set; } = false;
    public bool EsActivo { get; set; } = true;
    
    // Relaciones
    public List<UsuarioRol> UsuarioRoles { get; set; } = new();
}