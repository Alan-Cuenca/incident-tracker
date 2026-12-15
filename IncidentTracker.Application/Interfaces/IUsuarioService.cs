using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Enums;

namespace IncidentTracker.Application.Interfaces;

public interface IUsuarioService
{
    Task<UsuarioDto?> GetByIdAsync(int id);
    Task<UsuarioDto?> GetByIdentityUserIdAsync(string identityUserId);
    Task<UsuarioDto?> GetByEmailAsync(string email);
    Task<IEnumerable<UsuarioDto>> GetAllAsync();
    Task<IEnumerable<UsuarioDto>> GetSoporteTecnicoAsync(NivelSoporte nivel);
    Task<UsuarioDto?> GetSiguienteParaAsignacionAsync(NivelSoporte nivel);
    Task<UsuarioDto> CreateAsync(CreateUsuarioDto createUsuarioDto);
    Task<UsuarioDto> UpdateAsync(int id, UpdateUsuarioDto updateUsuarioDto);
    Task DeleteAsync(int id);
    /// <summary>What a user chooses to be notified about (the e-mail copy and comment notices).</summary>
    Task<UsuarioDto> ActualizarPreferenciasAsync(int id, bool notificarPorCorreo, bool notificarComentarios);
}