namespace IncidentTracker.Application.DTOs;

public class UpdateUsuarioDto
{
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public bool EsActivo { get; set; } = true;
}
