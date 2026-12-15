namespace FISEI.GestionIncidentesHCI.Domain.Enums;

public enum TipoRol
{
    Solicitante = 1,    // Estudiantes, profesores, etc.
    SoporteTecnico = 2, // Técnicos, expertos, proveedores
    SPOC = 3,          // Punto único de contacto
    Administrador = 4   // Admin del sistema
}