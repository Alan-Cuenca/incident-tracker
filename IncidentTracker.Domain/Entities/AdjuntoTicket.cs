namespace IncidentTracker.Domain.Entities;

/// <summary>A file attached to a ticket. The bytes live in the database, next to the ticket they belong to.</summary>
public class AdjuntoTicket
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int SubidoPorId { get; set; }
    public Usuario SubidoPor { get; set; } = null!;
    public string NombreArchivo { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public long Tamano { get; set; }
    /// <summary>
    /// The comment the file was sent with; null for one attached to the ticket itself. A file follows its comment:
    /// those of an internal note are hidden from the requester just like the note.
    /// </summary>
    public int? ComentarioId { get; set; }
    public ComentarioTicket? Comentario { get; set; }
    public byte[] Contenido { get; set; } = [];
    /// <summary>
    /// Where the bytes are when they are not in <see cref="Contenido"/> (which is then empty): the key of the file in
    /// the external store. Null means the file is in the database.
    /// </summary>
    public string? ClaveAlmacen { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
