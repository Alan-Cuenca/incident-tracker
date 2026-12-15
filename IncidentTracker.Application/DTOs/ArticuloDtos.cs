namespace IncidentTracker.Application.DTOs;

public class ArticuloDto
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Contenido { get; set; } = string.Empty;
    public string PalabrasClave { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public int AutorId { get; set; }
    public string AutorNombre { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaActualizacion { get; set; }
    /// <summary>Public articles are readable by everyone; the others only by support staff.</summary>
    public bool EsPublico { get; set; }
    /// <summary>How many tickets this article was linked to as part of their solution.</summary>
    public int ContadorUsos { get; set; }
    /// <summary>Average rating, 1 to 5; 0 while nobody has rated the article.</summary>
    public double CalificacionPromedio { get; set; }
    public int NumeroCalificaciones { get; set; }
    /// <summary>What the signed-in user rated it (only filled by <c>GetAsync</c>), or null.</summary>
    public int? MiCalificacion { get; set; }
}

/// <summary>Create (Id = 0) or edit an article.</summary>
public class SaveArticuloDto
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Contenido { get; set; } = string.Empty;
    public string PalabrasClave { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public bool EsPublico { get; set; } = true;
}
