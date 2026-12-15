namespace FISEI.GestionIncidentesHCI.Domain.Entities;

public class CatalogoServicio
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty; // Tipo de usuario al que va dirigido
    public int ResponsableId { get; set; }
    public Usuario Responsable { get; set; } = null!;
    public int SLAId { get; set; }
    public SLA SLA { get; set; } = null!;
    public bool EsActivo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    
    // Relaciones
    public List<Ticket> Tickets { get; set; } = new();
}