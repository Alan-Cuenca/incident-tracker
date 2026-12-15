namespace IncidentTracker.Domain.Entities;

public class ArticuloBDC
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Contenido { get; set; } = string.Empty;
    public string PalabrasClave { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public int AutorId { get; set; }
    public Usuario Autor { get; set; } = null!;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacion { get; set; }
    public bool EsPublico { get; set; } = true;
    public int ContadorUsos { get; set; } = 0;
    /// <summary>Average of the users' ratings (1 to 5); 0 while nobody has rated it.</summary>
    public double CalificacionPromedio { get; set; } = 0;
    public int NumeroCalificaciones { get; set; } = 0;
    
    // Relaciones
    public List<Ticket> TicketsRelacionados { get; set; } = new();
}