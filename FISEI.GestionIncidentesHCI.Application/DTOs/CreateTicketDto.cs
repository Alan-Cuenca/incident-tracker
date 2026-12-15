using FISEI.GestionIncidentesHCI.Domain.Enums;

namespace FISEI.GestionIncidentesHCI.Application.DTOs;

public class CreateTicketDto
{
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int CatalogoServicioId { get; set; }
    public PrioridadTicket Prioridad { get; set; } = PrioridadTicket.Media;
}