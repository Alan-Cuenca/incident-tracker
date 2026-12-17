using System.Globalization;
using System.Text.RegularExpressions;

namespace IncidentTracker.Web;

// The Domain and Application layers write their messages in Spanish, and some are stored in the database
// (ticket history, notifications). They are translated here, when they are shown.
public static partial class Textos
{
    private sealed record Plantilla(string Texto, Regex Patron, int[] Traducibles);

    // Messages with variable parts. The numbers are the parts that are words to translate too (a state, a level);
    // the others are names or figures and are copied as they are.
    private static readonly Plantilla[] Plantillas =
    [
        P("El ticket {0} está {1} y no admite adjuntos", 1),
        P("El ticket {0} está {1} y no admite cambios", 1),
        P("El ticket {0} está {1} y no admite comentarios", 1),
        P("El ticket {0} está {1} y no admite esta operación", 1),
        P("No se puede cambiar el estado a {0} desde aquí", 0),
        P("No se admiten archivos «{0}». Permitidos: {1}", 0),
        P("Un ticket admite hasta {0} adjuntos"),
        P("No se pudo analizar el archivo. Inténtalo de nuevo más tarde"),
        P("El contenido no corresponde a un archivo {0}"),
        P("El archivo no puede superar {0} MB"),
        P("{0} tiene {1} ticket(s) abierto(s) asignado(s): reasígnalos antes de desactivarlo"),
        P("{0} tiene {1} ticket(s) abierto(s) asignado(s): reasígnalos antes de quitarle el rol de soporte"),
        P("Ya existe un SLA llamado «{0}»"),
        P("Ya hay un SLA activo para la prioridad {0} («{1}»): desactívalo primero", 0),
        P("Ya existe un servicio llamado «{0}»"),
        P("El comentario no puede superar {0} caracteres"),
        P("El título no puede superar {0} caracteres"),
        P("La descripción no puede superar {0} caracteres"),
        P("El contenido no puede superar {0} caracteres"),
        P("El período no puede superar {0} días"),
        P("No hay usuarios disponibles para nivel {0}", 0),

        // Ticket history.
        P("Escalado a nivel {0}: {1}", 0, 1),
        P("Ticket asignado automáticamente a {0}"),
        P("Ticket asignado a {0}"),
        P("Estado cambiado de {0} a {1}", 0, 1),
        P("Adjunto agregado: {0}"),
        P("Adjunto eliminado: {0}"),
        P("Comentario agregado con {0} archivo(s)"),
        P("Nota interna agregada con {0} archivo(s)"),
        P("Un comentario admite hasta {0} archivos"),
        P("El archivo «{0}» contiene un virus ({1}) y no se guardó"),

        // Notifications.
        P("Se te asignó el ticket #{0}: {1}"),
        P("El ticket #{0} fue escalado al nivel {1} y quedó a tu cargo: {2}", 1),
        P("Tu ticket #{0} fue resuelto: {1}"),
        P("Venció el SLA del ticket #{0}: {1}"),
        P("Nuevo comentario en el ticket #{0}: {1}"),
        P("El ticket #{0} sigue sin primera respuesta y ya pasó su plazo: {1}"),
        P("El ticket #{0} forma parte de un problema recurrente: {1}"),
    ];

    /// <summary>The Spanish templates, so a test can check that every one has its English text.</summary>
    public static IEnumerable<string> PlantillasDeMensajes => Plantillas.Select(p => p.Texto);

    /// <summary>A message written by the lower layers, in the current language; unknown text is left as it is.</summary>
    public static string Mensaje(string? mensaje)
    {
        if (string.IsNullOrEmpty(mensaje) || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es")
            return mensaje ?? "";

        if (Recursos.GetString(mensaje) is { } exacto)
            return exacto;

        foreach (var plantilla in Plantillas)
        {
            var coincidencia = plantilla.Patron.Match(mensaje);
            if (!coincidencia.Success)
                continue;

            var valores = coincidencia.Groups.Values.Skip(1)
                .Select((grupo, i) => (object)(plantilla.Traducibles.Contains(i) ? Mensaje(grupo.Value) : grupo.Value))
                .ToArray();
            return T(plantilla.Texto, valores);
        }

        // Several validation errors arrive in one string.
        return mensaje.Contains("; ") ? string.Join("; ", mensaje.Split("; ").Select(Mensaje)) : mensaje;
    }

    private static Plantilla P(string texto, params int[] traducibles)
    {
        var patron = "^" + Regex.Replace(Regex.Escape(texto), @"\\\{\d}", "(.+?)") + "$";
        return new Plantilla(texto, new Regex(patron, RegexOptions.Singleline | RegexOptions.CultureInvariant), traducibles);
    }
}
