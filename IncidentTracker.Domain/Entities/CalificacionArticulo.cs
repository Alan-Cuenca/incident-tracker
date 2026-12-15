namespace IncidentTracker.Domain.Entities;

/// <summary>One user's rating (1 to 5) of a knowledge-base article. A user has at most one per article.</summary>
public class CalificacionArticulo
{
    public int Id { get; set; }
    public int ArticuloId { get; set; }
    public ArticuloBDC Articulo { get; set; } = null!;
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public int Valor { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
