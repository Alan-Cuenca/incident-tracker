using FISEI.GestionIncidentesHCI.Application.DTOs;
using FISEI.GestionIncidentesHCI.Domain.Enums;

namespace FISEI.GestionIncidentesHCI.Application.Interfaces;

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
}