namespace FISEI.GestionIncidentesHCI.Application.DTOs;

public class UsuarioDto
{
    public int Id { get; set; }
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public string NombreCompleto => $"{Nombres} {Apellidos}";
    public int CargaTrabajoActual { get; set; }
    public List<string> Roles { get; set; } = new();
}