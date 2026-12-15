using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Interfaces;

/// <summary>
/// Back-office operations: users and their roles, SLAs and the service catalog.
/// Every call takes the signed-in user and only an Administrador may make it.
/// </summary>
public interface IAdministracionService
{
    Task<IEnumerable<UsuarioAdminDto>> ListarUsuariosAsync(UsuarioDto actor);
    Task<IEnumerable<RolDto>> ListarRolesAsync(UsuarioDto actor);
    Task<UsuarioAdminDto> ActualizarUsuarioAsync(UsuarioDto actor, int usuarioId, UpdateUsuarioDto dto);
    Task<UsuarioAdminDto> CambiarRolesAsync(UsuarioDto actor, int usuarioId, IReadOnlyCollection<int> rolIds);

    Task<IEnumerable<SlaDto>> ListarSlasAsync(UsuarioDto actor);
    Task<SlaDto> GuardarSlaAsync(UsuarioDto actor, SaveSlaDto dto);

    Task<IEnumerable<ServicioAdminDto>> ListarServiciosAsync(UsuarioDto actor);
    Task<ServicioAdminDto> GuardarServicioAsync(UsuarioDto actor, SaveServicioDto dto);
}
