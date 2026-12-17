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
    /// <summary>
    /// What a user chooses to be notified about: whether to get e-mail at all, which kinds of notice to hide in the
    /// application (the obligatory ones cannot be hidden and are ignored here) and which not to e-mail.
    /// </summary>
    Task<UsuarioDto> ActualizarPreferenciasAsync(int id, bool notificarPorCorreo, CategoriaNotificacion sinAviso, CategoriaNotificacion sinCorreo);
}