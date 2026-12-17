using FluentValidation;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Mapping;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class UsuarioService : IUsuarioService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IRolRepository _roles;
    private readonly IValidator<CreateUsuarioDto> _createValidator;
    private readonly IValidator<UpdateUsuarioDto> _updateValidator;

    public UsuarioService(
        IUsuarioRepository usuarios,
        IRolRepository roles,
        IValidator<CreateUsuarioDto> createValidator,
        IValidator<UpdateUsuarioDto> updateValidator)
    {
        _usuarios = usuarios;
        _roles = roles;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<UsuarioDto?> GetByIdAsync(int id) => (await _usuarios.GetByIdAsync(id))?.ToDto();

    public async Task<UsuarioDto?> GetByIdentityUserIdAsync(string identityUserId) =>
        (await _usuarios.GetByIdentityUserIdAsync(identityUserId))?.ToDto();

    public async Task<UsuarioDto?> GetByEmailAsync(string email) => (await _usuarios.GetByEmailAsync(email))?.ToDto();

    public async Task<IEnumerable<UsuarioDto>> GetAllAsync() => (await _usuarios.GetAllAsync()).ToDtos();

    public async Task<IEnumerable<UsuarioDto>> GetSoporteTecnicoAsync(NivelSoporte nivel) =>
        (await _usuarios.GetSoporteTecnicoDisponibleAsync(nivel)).ToDtos();

    public async Task<UsuarioDto?> GetSiguienteParaAsignacionAsync(NivelSoporte nivel) =>
        (await _usuarios.GetSiguienteParaAsignacionAsync(nivel))?.ToDto();

    /// <summary>Creates the domain user for a login account, as a plain requester (Solicitante).</summary>
    public async Task<UsuarioDto> CreateAsync(CreateUsuarioDto dto)
    {
        Validar(await _createValidator.ValidateAsync(dto));

        if (await _usuarios.GetByIdentityUserIdAsync(dto.IdentityUserId) is not null)
            throw new DomainException("Esta cuenta ya tiene un usuario asociado");

        var usuario = new Usuario
        {
            IdentityUserId = dto.IdentityUserId,
            Nombres = dto.Nombres.Trim(),
            Apellidos = dto.Apellidos.Trim(),
            Email = dto.Email.Trim(),
            Telefono = dto.Telefono,
            Departamento = dto.Departamento,
            Cargo = dto.Cargo
        };

        var rolSolicitante = (await _roles.GetByTipoAsync(TipoRol.Solicitante)).FirstOrDefault();
        if (rolSolicitante is not null)
            usuario.UsuarioRoles.Add(new UsuarioRol { RolId = rolSolicitante.Id });

        await _usuarios.CreateAsync(usuario);
        // Reload so the DTO carries the role names.
        return (await _usuarios.GetByIdAsync(usuario.Id) ?? usuario).ToDto();
    }

    public async Task<UsuarioDto> UpdateAsync(int id, UpdateUsuarioDto dto)
    {
        Validar(await _updateValidator.ValidateAsync(dto));

        var usuario = await _usuarios.GetByIdAsync(id)
            ?? throw new DomainException("Usuario no encontrado");

        usuario.Nombres = dto.Nombres.Trim();
        usuario.Apellidos = dto.Apellidos.Trim();
        usuario.Telefono = dto.Telefono;
        usuario.Departamento = dto.Departamento;
        usuario.Cargo = dto.Cargo;
        usuario.EsActivo = dto.EsActivo;

        return (await _usuarios.UpdateAsync(usuario)).ToDto();
    }

    /// <summary>
    /// Deactivates instead of deleting: tickets and their history keep pointing at the user,
    /// and an inactive user is skipped by automatic assignment.
    /// </summary>
    public async Task DeleteAsync(int id)
    {
        var usuario = await _usuarios.GetByIdAsync(id)
            ?? throw new DomainException("Usuario no encontrado");

        usuario.EsActivo = false;
        await _usuarios.UpdateAsync(usuario);
    }

    public async Task<UsuarioDto> ActualizarPreferenciasAsync(int id, bool notificarPorCorreo, CategoriaNotificacion sinAviso, CategoriaNotificacion sinCorreo)
    {
        var usuario = await _usuarios.GetByIdAsync(id)
            ?? throw new DomainException("Usuario no encontrado");

        usuario.NotificarPorCorreo = notificarPorCorreo;
        usuario.SinAviso = sinAviso & CategoriaNotificacion.Todas & ~CategoriasNotificacion.Obligatorias;
        usuario.SinCorreo = sinCorreo & CategoriaNotificacion.Todas;
        return (await _usuarios.UpdateAsync(usuario)).ToDto();
    }

    private static void Validar(FluentValidation.Results.ValidationResult resultado)
    {
        if (!resultado.IsValid)
            throw new DomainException(string.Join("; ", resultado.Errors.Select(e => e.ErrorMessage)));
    }
}
