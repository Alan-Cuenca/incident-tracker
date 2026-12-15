using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.DTOs;

public class RolDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public TipoRol Tipo { get; set; }
    public NivelSoporte? NivelSoporte { get; set; }
}

/// <summary>A user as the administration screen sees them: also the inactive ones, with the ids of their roles.</summary>
public class UsuarioAdminDto
{
    public int Id { get; set; }
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Departamento { get; set; }
    public string? Cargo { get; set; }
    public bool EsActivo { get; set; }
    public int CargaTrabajoActual { get; set; }
    public List<int> RolIds { get; set; } = new();
    public List<string> Roles { get; set; } = new();
    public string NombreCompleto => $"{Nombres} {Apellidos}";
}

public class SlaDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int TiempoRespuestaHoras { get; set; }
    public int TiempoResolucionHoras { get; set; }
    public PrioridadTicket PrioridadAplicable { get; set; }
    public bool EsActivo { get; set; }
    public bool UsaHorarioLaboral { get; set; }
}

/// <summary>Create (Id = 0) or edit an SLA. Changes only affect tickets opened afterwards.</summary>
public class SaveSlaDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int TiempoRespuestaHoras { get; set; } = 4;
    public int TiempoResolucionHoras { get; set; } = 24;
    public PrioridadTicket PrioridadAplicable { get; set; } = PrioridadTicket.Media;
    public bool EsActivo { get; set; } = true;
    public bool UsaHorarioLaboral { get; set; }
}

public class ServicioAdminDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public int ResponsableId { get; set; }
    public string ResponsableNombre { get; set; } = string.Empty;
    public int SlaId { get; set; }
    public string SlaNombre { get; set; } = string.Empty;
    public bool EsActivo { get; set; }
}

/// <summary>Create (Id = 0) or edit a catalog service.</summary>
public class SaveServicioDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public int ResponsableId { get; set; }
    public int SlaId { get; set; }
    public bool EsActivo { get; set; } = true;
}
