using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.DTOs;

public class UsuarioDto
{
    public int Id { get; set; }
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public bool EsActivo { get; set; } = true;
    public bool NotificarPorCorreo { get; set; } = true;
    public CategoriaNotificacion SinAviso { get; set; }
    public CategoriaNotificacion SinCorreo { get; set; }
    public string NombreCompleto => $"{Nombres} {Apellidos}";
    public int CargaTrabajoActual { get; set; }
    public List<string> Roles { get; set; } = new();

    // What the user's active roles allow (the union over all of them).
    public List<TipoRol> TiposRol { get; set; } = new();
    public bool PuedeAsignarTickets { get; set; }
    public bool PuedeEscalarTickets { get; set; }
    public NivelSoporte? NivelSoporte { get; set; }

    public bool EsSoporte => TiposRol.Contains(TipoRol.SoporteTecnico);
    /// <summary>SPOC or Administrador: triages, assigns and can act on any ticket.</summary>
    public bool EsSupervisor => TiposRol.Contains(TipoRol.SPOC) || TiposRol.Contains(TipoRol.Administrador);
    /// <summary>Support agents and supervisors see every ticket; plain requesters only their own.</summary>
    public bool VeTodosLosTickets => EsSoporte || EsSupervisor;
}