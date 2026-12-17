using System.Globalization;
using System.Text;
using IncidentTracker.Application.DTOs;

namespace IncidentTracker.Application.Services;

public sealed class ReporteCsvOpciones
{
    /// <summary>Between cells: ";" where the decimal mark is a comma (Spanish spreadsheets), "," otherwise.</summary>
    public char Separador { get; init; } = ',';
    public char SeparadorDecimal { get; init; } = '.';
    /// <summary>Turns a Spanish label into the language of the file.</summary>
    public Func<string, string> Traducir { get; init; } = texto => texto;
    /// <summary>How a row is named: (group, name as stored) to the text shown, e.g. a status or priority in the file's language.</summary>
    public Func<string, string, string> NombreDeFila { get; init; } = (_, nombre) => nombre;
}

/// <summary>
/// A report as one flat table that opens in any spreadsheet: first the whole period, then one block of rows per
/// grouping (service, agent, priority, status) and the trend, day by day or week by week.
/// </summary>
public static class ReporteCsv
{
    public static string Generar(ReporteDto reporte, ReporteCsvOpciones opciones)
    {
        var t = opciones.Traducir;
        var csv = new StringBuilder();

        void Fila(params string[] celdas) => csv.Append(string.Join(opciones.Separador, celdas)).Append("\r\n");
        string Texto(string valor) => CeldaDeTexto(valor, opciones.Separador);
        string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
        string Decimal(double? valor) => valor is double v
            ? v.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', opciones.SeparadorDecimal)
            : "";

        Fila(Texto(t("Grupo")), Texto(t("Nombre")), Texto(t("Total")), Texto(t("Abiertos")), Texto(t("Resueltos")),
            Texto(t("Fuera de SLA")), Texto(t("Resolución media (h)")), Texto(t("Cancelados")),
            Texto(t("Cumplimiento del SLA (%)")), Texto(t("Primera respuesta media (h)")));

        // The whole period; the last three columns only mean something here.
        Fila(Texto(t("General")), Texto(t("Todos los tickets")), Entero(reporte.Total), Entero(reporte.Abiertos),
            Entero(reporte.Resueltos), Entero(reporte.SlaIncumplidos), Decimal(reporte.HorasMediasResolucion),
            Entero(reporte.Cancelados), Decimal(reporte.PorcentajeCumplimientoSla), Decimal(reporte.HorasMediasPrimeraRespuesta));

        void Grupo(string clave, IEnumerable<ReporteFilaDto> filas)
        {
            foreach (var f in filas)
                Fila(Texto(t(clave)), Texto(opciones.NombreDeFila(clave, f.Nombre)), Entero(f.Total), Entero(f.Abiertos),
                    Entero(f.Resueltos), Entero(f.SlaIncumplidos), Decimal(f.HorasMediasResolucion), "", "", "");
        }

        Grupo("Servicio", reporte.PorServicio);
        Grupo("Agente", reporte.PorAgente);
        Grupo("Prioridad", reporte.PorPrioridad);
        Grupo("Estado", reporte.PorEstado);

        // One row per day or week: Total is what was opened, Resueltos what was resolved, the rest means nothing here.
        var tendencia = reporte.Granularidad == GranularidadTendencia.Dia ? "Tendencia por día" : "Tendencia por semana";
        foreach (var p in reporte.Tendencia)
            Fila(Texto(t(tendencia)), p.Inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Entero(p.Creados), "",
                Entero(p.Resueltos), "", "", "", "", "");
        return csv.ToString();
    }

    /// <summary>
    /// A name typed by a person ends up in a spreadsheet: one that starts with = + - or @ would run as a formula
    /// when the file is opened, so it is marked as text. Quoted when it holds the separator, quotes or line breaks.
    /// </summary>
    internal static string CeldaDeTexto(string valor, char separador)
    {
        if (valor.Length > 0 && "=+-@\t\r".Contains(valor[0]))
            valor = "'" + valor;
        return valor.IndexOfAny([separador, '"', '\r', '\n']) >= 0
            ? "\"" + valor.Replace("\"", "\"\"") + "\""
            : valor;
    }
}
