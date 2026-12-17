namespace IncidentTracker.Domain.Enums;

/// <summary>The kinds of notice a user can get. Each user chooses, per kind, whether it is shown and whether it is e-mailed.</summary>
[Flags]
public enum CategoriaNotificacion
{
    Ninguna = 0,
    /// <summary>A ticket was assigned to the user.</summary>
    Asignacion = 1,
    /// <summary>A ticket was escalated to the user's care.</summary>
    Escalamiento = 2,
    /// <summary>The user's ticket was resolved.</summary>
    Resolucion = 4,
    /// <summary>Somebody commented on the user's ticket.</summary>
    Comentarios = 8,
    /// <summary>A resolution or first-response deadline passed.</summary>
    Sla = 16,
    /// <summary>A ticket is part of a recurring problem.</summary>
    ProblemaRecurrente = 32,
    Todas = Asignacion | Escalamiento | Resolucion | Comentarios | Sla | ProblemaRecurrente
}

public static class CategoriasNotificacion
{
    /// <summary>Every single category, in the order they are listed to the user.</summary>
    public static readonly IReadOnlyList<CategoriaNotificacion> Lista =
    [
        CategoriaNotificacion.Asignacion, CategoriaNotificacion.Escalamiento, CategoriaNotificacion.Sla,
        CategoriaNotificacion.Resolucion, CategoriaNotificacion.Comentarios, CategoriaNotificacion.ProblemaRecurrente
    ];

    /// <summary>
    /// Notices that always show in the application, because somebody has to act on them or a deadline depends on them.
    /// Their e-mail copy can still be switched off.
    /// </summary>
    public const CategoriaNotificacion Obligatorias =
        CategoriaNotificacion.Asignacion | CategoriaNotificacion.Escalamiento | CategoriaNotificacion.Sla;
}
