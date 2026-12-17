using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;

namespace IncidentTracker.Application.Tests;

public class ReporteCsvTests
{
    private static ReporteDto Reporte(params ReporteFilaDto[] servicios) => new()
    {
        Total = 10, Abiertos = 3, Resueltos = 6, Cancelados = 1, SlaCumplidos = 5, SlaIncumplidos = 1,
        HorasMediasResolucion = 12.34, HorasMediasPrimeraRespuesta = 0.5,
        PorServicio = [.. servicios]
    };

    private static ReporteFilaDto Fila(string nombre, int total = 4) =>
        new() { Nombre = nombre, Total = total, Abiertos = 1, Resueltos = 3, SlaIncumplidos = 0, HorasMediasResolucion = 2.25 };

    private static string[] Lineas(string csv) => csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void FirstComesTheHeader_ThenTheWholePeriod_ThenEachGroup()
    {
        var reporte = Reporte(Fila("Red e Internet"));
        reporte.PorAgente = [Fila("Tomás Nivel1")];
        reporte.PorPrioridad = [Fila("Alta")];
        reporte.PorEstado = [Fila("Abierto")];

        var lineas = Lineas(ReporteCsv.Generar(reporte, new ReporteCsvOpciones()));

        Assert.Equal("Grupo,Nombre,Total,Abiertos,Resueltos,Fuera de SLA,Resolución media (h),Cancelados,Cumplimiento del SLA (%),Primera respuesta media (h)", lineas[0]);
        Assert.Equal("General,Todos los tickets,10,3,6,1,12.3,1,83.3,0.5", lineas[1]);
        Assert.Equal("Servicio,Red e Internet,4,1,3,0,2.3,,,", lineas[2]);
        Assert.Equal(new[] { "Agente", "Prioridad", "Estado" }, lineas.Skip(3).Select(l => l.Split(',')[0]));
    }

    [Fact]
    public void WithSpanishSettings_ItUsesSemicolonsAndADecimalComma()
    {
        var csv = ReporteCsv.Generar(Reporte(), new ReporteCsvOpciones { Separador = ';', SeparadorDecimal = ',' });

        Assert.Equal("General;Todos los tickets;10;3;6;1;12,3;1;83,3;0,5", Lineas(csv)[1]);
    }

    [Fact]
    public void WhatHasNoValue_IsLeftEmpty_NotZero()
    {
        var vacio = new ReporteDto();

        var general = Lineas(ReporteCsv.Generar(vacio, new ReporteCsvOpciones()))[1];

        Assert.Equal("General,Todos los tickets,0,0,0,0,,0,,", general);
    }

    [Fact]
    public void LabelsAndNamesAreTranslatedByTheCaller()
    {
        var csv = ReporteCsv.Generar(Reporte(Fila("Alta")), new ReporteCsvOpciones
        {
            Traducir = t => t == "Servicio" ? "Service" : t,
            NombreDeFila = (_, nombre) => nombre.ToUpperInvariant()
        });

        Assert.Equal("Service,ALTA,4,1,3,0,2.3,,,", Lineas(csv)[2]);
    }

    [Theory]
    [InlineData("Redes, Wi-Fi", "\"Redes, Wi-Fi\"")]
    [InlineData("Dice \"hola\"", "\"Dice \"\"hola\"\"\"")]
    [InlineData("Dos\nlíneas", "\"Dos\nlíneas\"")]
    public void ANameWithTheSeparatorQuotesOrLineBreaks_IsQuoted(string nombre, string esperado)
    {
        var csv = ReporteCsv.Generar(Reporte(Fila(nombre)), new ReporteCsvOpciones());

        Assert.Contains($"Servicio,{esperado},4,", csv);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")")]
    [InlineData("+cmd|' /C calc'!A0")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1)")]
    public void ANameThatWouldRunAsAFormula_IsMarkedAsText(string nombre)
    {
        var csv = ReporteCsv.Generar(Reporte(Fila(nombre)), new ReporteCsvOpciones());

        var celda = Lineas(csv)[2];
        Assert.StartsWith("Servicio,'", celda.Replace("\"", ""));
    }

    [Fact]
    public void AnOrdinaryNameWithAHyphenInside_IsNotChanged()
    {
        var csv = ReporteCsv.Generar(Reporte(Fila("Wi-Fi")), new ReporteCsvOpciones());

        Assert.StartsWith("Servicio,Wi-Fi,4,", Lineas(csv)[2]);
    }

    [Fact]
    public void TheTrendComesLast_OneRowPerDay_WithTheOpenedAndResolvedCounts()
    {
        var reporte = Reporte(Fila("Red"));
        reporte.Granularidad = GranularidadTendencia.Dia;
        reporte.Tendencia =
        [
            new() { Inicio = new DateTime(2026, 12, 1), Creados = 3, Resueltos = 2 },
            new() { Inicio = new DateTime(2026, 12, 2), Creados = 0, Resueltos = 1 }
        ];

        var lineas = Lineas(ReporteCsv.Generar(reporte, new ReporteCsvOpciones()));

        Assert.Equal("Tendencia por día,2026-12-01,3,,2,,,,,", lineas[^2]);
        Assert.Equal("Tendencia por día,2026-12-02,0,,1,,,,,", lineas[^1]);
    }

    [Fact]
    public void AWeeklyTrendSaysSo()
    {
        var reporte = Reporte();
        reporte.Granularidad = GranularidadTendencia.Semana;
        reporte.Tendencia = [new() { Inicio = new DateTime(2026, 11, 30), Creados = 1 }];

        Assert.StartsWith("Tendencia por semana,2026-11-30,1,", Lineas(ReporteCsv.Generar(reporte, new ReporteCsvOpciones()))[^1]);
    }
}
