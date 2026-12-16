using IncidentTracker.Application.DTOs;
using IncidentTracker.Domain.Enums;
using System.Globalization;
using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web.Components.Shared;

/// <summary>Display helpers shared by the ticket pages.</summary>
public static class Format
{
    public static string Fecha(DateTime utc) => utc.ToLocalTime().ToString(T("dd/MM/yyyy HH:mm"), CultureInfo.CurrentCulture);

    public static string Fecha(DateTime? utc) => utc is null ? "—" : Fecha(utc.Value);

    public static string Estado(EstadoTicket estado) => T(estado switch
    {
        EstadoTicket.EnProgreso => "En progreso",
        EstadoTicket.PendienteUsuario => "Pendiente del usuario",
        EstadoTicket.PendienteProveedor => "Pendiente del proveedor",
        _ => estado.ToString()
    });

    public static string Prioridad(PrioridadTicket prioridad) => T(prioridad.ToString());

    /// <summary>First letter of a name, for the avatar dots of the activity timeline.</summary>
    public static string Inicial(string? nombre) =>
        string.IsNullOrWhiteSpace(nombre) ? "?" : nombre.Trim()[..1].ToUpperInvariant();

    public static string EstadoClase(EstadoTicket estado) => estado switch
    {
        EstadoTicket.Nuevo => "text-bg-primary",
        EstadoTicket.Asignado or EstadoTicket.EnProgreso => "text-bg-info",
        EstadoTicket.PendienteUsuario or EstadoTicket.PendienteProveedor => "text-bg-warning",
        EstadoTicket.Escalado => "text-bg-danger",
        EstadoTicket.Resuelto => "text-bg-success",
        _ => "text-bg-secondary"
    };

    public static string PrioridadClase(PrioridadTicket prioridad) => prioridad switch
    {
        PrioridadTicket.Urgente => "text-bg-danger",
        PrioridadTicket.Critica => "text-bg-danger",
        PrioridadTicket.Alta => "text-bg-warning",
        PrioridadTicket.Media => "text-bg-info",
        _ => "text-bg-light border"
    };

    public static string Nivel(NivelSoporte nivel) => T(nivel switch
    {
        NivelSoporte.Tecnico => "Técnico (N1)",
        NivelSoporte.Experto => "Experto (N2)",
        NivelSoporte.Proveedor => "Proveedor (N3)",
        _ => nivel.ToString()
    });

    public static string Accion(TipoAccionTicket accion) => T(accion switch
    {
        TipoAccionTicket.Creacion => "Creación",
        TipoAccionTicket.Asignacion => "Asignación",
        TipoAccionTicket.CambioEstado => "Cambio de estado",
        TipoAccionTicket.Comentario => "Comentario",
        TipoAccionTicket.Escalamiento => "Escalamiento",
        TipoAccionTicket.Resolucion => "Resolución",
        TipoAccionTicket.Cierre => "Cierre",
        TipoAccionTicket.Reapertura => "Reapertura",
        _ => accion.ToString()
    });

    /// <summary>Overdue and still running: a ticket waiting for the requester has its SLA clock stopped.</summary>
    public static bool SlaVencido(TicketDto t) =>
        t.EstaAbierto && !t.SlaEnPausa && t.FechaVencimientoSLA is { } vence && vence < DateTime.UtcNow;

    /// <summary>"vence en 3 h" / "vencido hace 2 d", or "—" when the ticket is no longer open.</summary>
    public static string Sla(TicketDto t)
    {
        if (!t.EstaAbierto || t.FechaVencimientoSLA is not { } vence)
            return "—";
        if (t.SlaEnPausa)
            return T("en pausa (espera al solicitante)");

        var diferencia = vence - DateTime.UtcNow;
        var texto = Duracion(diferencia.Duration());
        return diferencia < TimeSpan.Zero ? T("vencido hace {0}", texto) : T("vence en {0}", texto);
    }

    /// <summary>One decimal with a point, whatever the culture of the server (so the page reads the same everywhere).</summary>
    public static string Decimal(double valor) => valor.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>"512 B", "48 KB", "2.3 MB".</summary>
    public static string Tamano(long bytes) =>
        bytes >= 1024 * 1024 ? $"{Decimal(bytes / 1024.0 / 1024.0)} MB" :
        bytes >= 1024 ? $"{bytes / 1024.0:0} KB" :
        $"{bytes} B";

    private static string Duracion(TimeSpan t) =>
        t.TotalDays >= 2 ? $"{(int)t.TotalDays} d" :
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h" :
        $"{Math.Max(1, (int)t.TotalMinutes)} min";
}
