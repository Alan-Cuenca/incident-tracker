namespace FISEI.GestionIncidentesHCI.Application.Interfaces;

public interface INotificationService
{
    Task EnviarNotificacionTicketAsignadoAsync(int ticketId, int usuarioId);
    Task EnviarNotificacionTicketEscaladoAsync(int ticketId, int usuarioId);
    Task EnviarNotificacionTicketResueltoAsync(int ticketId, int usuarioId);
    Task EnviarNotificacionSLAVencidoAsync(int ticketId);
    Task EnviarNotificacionProblemaRecurrenteAsync(int ticketId);
    Task NotificarEnTiempoRealAsync(int usuarioId, string mensaje);
}