using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Domain.Interfaces;

public interface IUsuarioRepository
{
    Task<Usuario?> GetByIdAsync(int id);
    Task<Usuario?> GetByIdentityUserIdAsync(string identityUserId);
    Task<Usuario?> GetByEmailAsync(string email);
    Task<IEnumerable<Usuario>> GetAllAsync();
    Task<IEnumerable<Usuario>> GetByRolAsync(int rolId);
    Task<IEnumerable<Usuario>> GetSoporteTecnicoDisponibleAsync(NivelSoporte nivel);
    Task<Usuario?> GetSiguienteParaAsignacionAsync(NivelSoporte nivel);
    Task<Usuario> CreateAsync(Usuario usuario);
    Task<Usuario> UpdateAsync(Usuario usuario);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task ActualizarCargaTrabajoAsync(int usuarioId, int delta);
    /// <summary>Leaves the user with exactly these roles (adds the missing ones, removes the others).</summary>
    Task ReemplazarRolesAsync(int usuarioId, IReadOnlyCollection<int> rolIds);
}