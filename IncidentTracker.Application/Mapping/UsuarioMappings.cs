using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Entities;

namespace IncidentTracker.Application.Mapping;

public static class UsuarioMappings
{
    public static UsuarioDto ToDto(this Usuario usuario) => new()
    {
        Id = usuario.Id,
        Nombres = usuario.Nombres,
        Apellidos = usuario.Apellidos,
        Email = usuario.Email,
        Telefono = usuario.Telefono,
        Departamento = usuario.Departamento,
        Cargo = usuario.Cargo,
        EsActivo = usuario.EsActivo,
        NotificarPorCorreo = usuario.NotificarPorCorreo,
        SinAviso = usuario.SinAviso,
        SinCorreo = usuario.SinCorreo,
        CargaTrabajoActual = usuario.CargaTrabajoActual,
        Roles = RolesActivos(usuario).Select(r => r.Nombre).ToList(),
        TiposRol = RolesActivos(usuario).Select(r => r.Tipo).Distinct().ToList(),
        PuedeAsignarTickets = RolesActivos(usuario).Any(r => r.PuedeAsignarTickets),
        PuedeEscalarTickets = RolesActivos(usuario).Any(r => r.PuedeEscalarTickets),
        NivelSoporte = RolesActivos(usuario).Where(r => r.NivelSoporte != null).Min(r => r.NivelSoporte)
    };

    private static IEnumerable<Rol> RolesActivos(Usuario usuario) => usuario.UsuarioRoles
        .Where(ur => ur.EsActivo && ur.Rol is { EsActivo: true })
        .Select(ur => ur.Rol);

    public static IEnumerable<UsuarioDto> ToDtos(this IEnumerable<Usuario> usuarios) =>
        usuarios.Select(u => u.ToDto()).ToList();
}
