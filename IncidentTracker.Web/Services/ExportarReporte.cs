using System.Globalization;
using System.Text;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Web.Components.Shared;
using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web.Services;

/// <summary>What the Reports page and the CSV download share, so both cover exactly the same tickets.</summary>
public static class ExportarReporte
{
    /// <summary>Whole local days (the server's), from the first to the last one included, as the UTC range the tickets use.</summary>
    public static (DateTime Inicio, DateTime Fin) Periodo(DateTime desde, DateTime hasta) =>
        (DateTime.SpecifyKind(desde.Date, DateTimeKind.Local).ToUniversalTime(),
         DateTime.SpecifyKind(hasta.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime());

    /// <summary>Where the days of the trend begin and end: the server's.</summary>
    public static TimeZoneInfo Zona => TimeZoneInfo.Local;

    public static string Ruta(DateTime desde, DateTime hasta) =>
        $"reportes/exportar?desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}";

    /// <summary>UTF-8 with a byte-order mark, so Excel reads the accents. Separators follow the interface language.</summary>
    public static byte[] Csv(ReporteDto reporte)
    {
        var español = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        var texto = ReporteCsv.Generar(reporte, new ReporteCsvOpciones
        {
            Separador = español ? ';' : ',',
            SeparadorDecimal = español ? ',' : '.',
            Traducir = T,
            NombreDeFila = (grupo, nombre) => grupo switch
            {
                "Estado" => Format.Estado(Enum.Parse<EstadoTicket>(nombre)),
                "Prioridad" => T(nombre),
                // The groups of tickets with no service or agent come as "(sin …)".
                _ => nombre.StartsWith('(') ? T(nombre) : nombre
            }
        });
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(texto)];
    }

    public static string NombreDeArchivo(DateOnly desde, DateOnly hasta) => $"reporte-{desde:yyyy-MM-dd}_{hasta:yyyy-MM-dd}.csv";
}
