namespace FISEI.GestionIncidentesHCI.Domain.Enums;

public enum EstadoTicket
{
    Nuevo = 1,
    Asignado = 2,
    EnProgreso = 3,
    PendienteUsuario = 4,
    PendienteProveedor = 5,
    Escalado = 6,
    Resuelto = 7,
    Cerrado = 8,
    Cancelado = 9
}