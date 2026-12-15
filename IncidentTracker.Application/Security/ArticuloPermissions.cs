using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Security;

/// <summary>Who may read and write knowledge-base articles.</summary>
public static class ArticuloPermissions
{
    public static bool PuedeVer(UsuarioDto u, ArticuloDto a) => a.EsPublico || u.VeTodosLosTickets;

    /// <summary>Support staff and supervisors write articles.</summary>
    public static bool PuedeCrear(UsuarioDto u) => u.VeTodosLosTickets;

    /// <summary>The author edits their own; supervisors edit any.</summary>
    public static bool PuedeEditar(UsuarioDto u, ArticuloDto a) =>
        u.EsSupervisor || (u.VeTodosLosTickets && a.AutorId == u.Id);
}
