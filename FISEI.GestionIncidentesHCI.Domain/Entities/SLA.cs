namespace FISEI.GestionIncidentesHCI.Domain.Entities;

public class SLA
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int TiempoRespuestaHoras { get; set; } // Tiempo para primera respuesta
    public int TiempoResolucionHoras { get; set; } // Tiempo para resolver
    public PrioridadTicket PrioridadAplicable { get; set; }
    public bool EsActivo { get; set; } = true;
    
    // Relaciones
    public List<CatalogoServicio> CatalogosServicio { get; set; } = new();
}