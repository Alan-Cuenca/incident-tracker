using FluentValidation;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

public class AdministracionService : IAdministracionService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IRolRepository _roles;
    private readonly ISlaRepository _slas;
    private readonly ICatalogoServicioRepository _catalogos;
    private readonly IUnitOfWork _uow;
    private readonly IValidator<UpdateUsuarioDto> _usuarioValidator;
    private readonly IValidator<SaveSlaDto> _slaValidator;
    private readonly IValidator<SaveServicioDto> _servicioValidator;

    public AdministracionService(
        IUsuarioRepository usuarios,
        IRolRepository roles,
        ISlaRepository slas,
        ICatalogoServicioRepository catalogos,
        IUnitOfWork uow,
        IValidator<UpdateUsuarioDto> usuarioValidator,
        IValidator<SaveSlaDto> slaValidator,
        IValidator<SaveServicioDto> servicioValidator)
    {
        _usuarios = usuarios;
        _roles = roles;
        _slas = slas;
        _catalogos = catalogos;
        _uow = uow;
        _usuarioValidator = usuarioValidator;
        _slaValidator = slaValidator;
        _servicioValidator = servicioValidator;
    }

    private static void RequireAdmin(UsuarioDto actor)
    {
        if (!actor.TiposRol.Contains(TipoRol.Administrador))
            throw new AccesoDenegadoException();
    }

    private static void Validar(FluentValidation.Results.ValidationResult resultado)
    {
        if (!resultado.IsValid)
            throw new DomainException(string.Join("; ", resultado.Errors.Select(e => e.ErrorMessage)));
    }

    // ---------- Usuarios y roles ----------

    public async Task<IEnumerable<UsuarioAdminDto>> ListarUsuariosAsync(UsuarioDto actor)
    {
        RequireAdmin(actor);
        return (await _usuarios.GetAllAsync()).Select(ToAdminDto).ToList();
    }

    public async Task<IEnumerable<RolDto>> ListarRolesAsync(UsuarioDto actor)
    {
        RequireAdmin(actor);
        return (await _roles.GetAllAsync())
            .Where(r => r.EsActivo)
            .Select(r => new RolDto { Id = r.Id, Nombre = r.Nombre, Descripcion = r.Descripcion, Tipo = r.Tipo, NivelSoporte = r.NivelSoporte })
            .ToList();
    }

    public Task<UsuarioAdminDto> ActualizarUsuarioAsync(UsuarioDto actor, int usuarioId, UpdateUsuarioDto dto) => _uow.ExecuteAsync(async () =>
    {
        RequireAdmin(actor);
        Validar(await _usuarioValidator.ValidateAsync(dto));

        var usuario = await _usuarios.GetByIdAsync(usuarioId) ?? throw new DomainException("Usuario no encontrado");

        if (usuario.EsActivo && !dto.EsActivo)
        {
            // Locking yourself out would leave nobody able to undo it, and a deactivated agent still holding
            // tickets would leave them with an owner who can never act on them.
            if (usuarioId == actor.Id)
                throw new DomainException("No puedes desactivar tu propia cuenta");
            if (usuario.CargaTrabajoActual > 0)
                throw new DomainException(
                    $"{usuario.Nombres} {usuario.Apellidos} tiene {usuario.CargaTrabajoActual} ticket(s) abierto(s) asignado(s): reasígnalos antes de desactivarlo");
        }

        usuario.Nombres = dto.Nombres.Trim();
        usuario.Apellidos = dto.Apellidos.Trim();
        usuario.Telefono = dto.Telefono;
        usuario.Departamento = dto.Departamento;
        usuario.Cargo = dto.Cargo;
        usuario.EsActivo = dto.EsActivo;
        await _usuarios.UpdateAsync(usuario);

        return await RecargarAsync(usuarioId);
    });

    public Task<UsuarioAdminDto> CambiarRolesAsync(UsuarioDto actor, int usuarioId, IReadOnlyCollection<int> rolIds) => _uow.ExecuteAsync(async () =>
    {
        RequireAdmin(actor);

        var usuario = await _usuarios.GetByIdAsync(usuarioId) ?? throw new DomainException("Usuario no encontrado");
        var ids = rolIds.Distinct().ToList();
        if (ids.Count == 0)
            throw new DomainException("Selecciona al menos un rol");

        var roles = new List<Rol>();
        foreach (var id in ids)
        {
            var rol = await _roles.GetByIdAsync(id);
            if (rol is null || !rol.EsActivo)
                throw new DomainException("Alguno de los roles no existe o está inactivo");
            roles.Add(rol);
        }

        if (usuarioId == actor.Id && roles.All(r => r.Tipo != TipoRol.Administrador))
            throw new DomainException("No puedes quitarte a ti mismo el rol de administrador");

        // An agent who stops being support staff while holding tickets would strand them.
        var eraSoporte = usuario.UsuarioRoles.Any(ur => ur.EsActivo && ur.Rol.EsActivo && ur.Rol.Tipo == TipoRol.SoporteTecnico);
        if (eraSoporte && roles.All(r => r.Tipo != TipoRol.SoporteTecnico) && usuario.CargaTrabajoActual > 0)
            throw new DomainException(
                $"{usuario.Nombres} {usuario.Apellidos} tiene {usuario.CargaTrabajoActual} ticket(s) abierto(s) asignado(s): reasígnalos antes de quitarle el rol de soporte");

        await _usuarios.ReemplazarRolesAsync(usuarioId, ids);
        return await RecargarAsync(usuarioId);
    });

    private async Task<UsuarioAdminDto> RecargarAsync(int usuarioId) =>
        ToAdminDto(await _usuarios.GetByIdAsync(usuarioId) ?? throw new DomainException("Usuario no encontrado"));

    private static UsuarioAdminDto ToAdminDto(Usuario u)
    {
        var activos = u.UsuarioRoles.Where(ur => ur.EsActivo && ur.Rol is { EsActivo: true }).ToList();
        return new UsuarioAdminDto
        {
            Id = u.Id,
            Nombres = u.Nombres,
            Apellidos = u.Apellidos,
            Email = u.Email,
            Telefono = u.Telefono,
            Departamento = u.Departamento,
            Cargo = u.Cargo,
            EsActivo = u.EsActivo,
            CargaTrabajoActual = u.CargaTrabajoActual,
            RolIds = activos.Select(ur => ur.RolId).ToList(),
            Roles = activos.Select(ur => ur.Rol.Nombre).ToList()
        };
    }

    // ---------- SLAs ----------

    public async Task<IEnumerable<SlaDto>> ListarSlasAsync(UsuarioDto actor)
    {
        RequireAdmin(actor);
        return (await _slas.GetAllAsync()).Select(ToDto).ToList();
    }

    public Task<SlaDto> GuardarSlaAsync(UsuarioDto actor, SaveSlaDto dto) => _uow.ExecuteAsync(async () =>
    {
        RequireAdmin(actor);
        Validar(await _slaValidator.ValidateAsync(dto));

        var nombre = dto.Nombre.Trim();
        var todos = (await _slas.GetAllAsync()).ToList();

        if (todos.Any(s => s.Id != dto.Id && string.Equals(s.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException($"Ya existe un SLA llamado «{nombre}»");

        // Ticket deadlines come from the active SLA of the ticket's priority, so there can be only one.
        if (dto.EsActivo && todos.FirstOrDefault(s => s.Id != dto.Id && s.EsActivo && s.PrioridadAplicable == dto.PrioridadAplicable) is { } otro)
            throw new DomainException($"Ya hay un SLA activo para la prioridad {dto.PrioridadAplicable} («{otro.Nombre}»): desactívalo primero");

        if (dto.Id == 0)
        {
            var nuevo = new SLA();
            Aplicar(nuevo, dto, nombre);
            return ToDto(await _slas.CreateAsync(nuevo));
        }

        var sla = await _slas.GetByIdAsync(dto.Id) ?? throw new DomainException("SLA no encontrado");
        Aplicar(sla, dto, nombre);
        return ToDto(await _slas.UpdateAsync(sla));
    });

    private static void Aplicar(SLA sla, SaveSlaDto dto, string nombre)
    {
        sla.Nombre = nombre;
        sla.Descripcion = dto.Descripcion.Trim();
        sla.TiempoRespuestaHoras = dto.TiempoRespuestaHoras;
        sla.TiempoResolucionHoras = dto.TiempoResolucionHoras;
        sla.PrioridadAplicable = dto.PrioridadAplicable;
        sla.EsActivo = dto.EsActivo;
        sla.UsaHorarioLaboral = dto.UsaHorarioLaboral;
    }

    private static SlaDto ToDto(SLA s) => new()
    {
        Id = s.Id,
        Nombre = s.Nombre,
        Descripcion = s.Descripcion,
        TiempoRespuestaHoras = s.TiempoRespuestaHoras,
        TiempoResolucionHoras = s.TiempoResolucionHoras,
        PrioridadAplicable = s.PrioridadAplicable,
        EsActivo = s.EsActivo,
        UsaHorarioLaboral = s.UsaHorarioLaboral
    };

    // ---------- Catálogo de servicios ----------

    public async Task<IEnumerable<ServicioAdminDto>> ListarServiciosAsync(UsuarioDto actor)
    {
        RequireAdmin(actor);
        return (await _catalogos.GetAllAsync()).Select(ToDto).ToList();
    }

    public Task<ServicioAdminDto> GuardarServicioAsync(UsuarioDto actor, SaveServicioDto dto) => _uow.ExecuteAsync(async () =>
    {
        RequireAdmin(actor);
        Validar(await _servicioValidator.ValidateAsync(dto));

        var nombre = dto.Nombre.Trim();
        var responsable = await _usuarios.GetByIdAsync(dto.ResponsableId);
        if (responsable is null || !responsable.EsActivo)
            throw new DomainException("El responsable no existe o está inactivo");
        var sla = await _slas.GetByIdAsync(dto.SlaId) ?? throw new DomainException("El SLA seleccionado no existe");

        var existentes = (await _catalogos.GetAllAsync()).ToList();
        if (existentes.Any(c => c.Id != dto.Id && string.Equals(c.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException($"Ya existe un servicio llamado «{nombre}»");

        CatalogoServicio servicio;
        if (dto.Id == 0)
        {
            servicio = await _catalogos.CreateAsync(new CatalogoServicio
            {
                Nombre = nombre,
                Descripcion = dto.Descripcion.Trim(),
                Area = dto.Area.Trim(),
                ResponsableId = dto.ResponsableId,
                SLAId = dto.SlaId,
                EsActivo = dto.EsActivo
            });
        }
        else
        {
            servicio = await _catalogos.GetByIdAsync(dto.Id) ?? throw new DomainException("Servicio no encontrado");
            servicio.Nombre = nombre;
            servicio.Descripcion = dto.Descripcion.Trim();
            servicio.Area = dto.Area.Trim();
            servicio.ResponsableId = dto.ResponsableId;
            servicio.SLAId = dto.SlaId;
            servicio.SLA = sla;
            servicio.EsActivo = dto.EsActivo;
            await _catalogos.UpdateAsync(servicio);
        }

        return ToDto(await _catalogos.GetByIdAsync(servicio.Id) ?? servicio);
    });

    private static ServicioAdminDto ToDto(CatalogoServicio c) => new()
    {
        Id = c.Id,
        Nombre = c.Nombre,
        Descripcion = c.Descripcion,
        Area = c.Area,
        ResponsableId = c.ResponsableId,
        ResponsableNombre = c.Responsable is null ? string.Empty : $"{c.Responsable.Nombres} {c.Responsable.Apellidos}".Trim(),
        SlaId = c.SLAId,
        SlaNombre = c.SLA?.Nombre ?? string.Empty,
        EsActivo = c.EsActivo
    };
}
