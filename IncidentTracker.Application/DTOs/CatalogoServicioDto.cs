namespace IncidentTracker.Application.DTOs;

public class CatalogoServicioDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string SlaNombre { get; set; } = string.Empty;
    public int TiempoRespuestaHoras { get; set; }
    public int TiempoResolucionHoras { get; set; }
}
