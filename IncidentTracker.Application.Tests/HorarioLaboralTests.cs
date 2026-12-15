using IncidentTracker.Application.Services;

namespace IncidentTracker.Application.Tests;

public class HorarioLaboralTests
{
    // Defaults: Monday to Friday, 08:00-17:00 local time, UTC-5. 2026-12-14 is a Monday.
    private readonly HorarioLaboral _sut = new();

    private static DateTime Local(int dia, int hora, int minuto = 0) =>
        new DateTime(2026, 12, dia, hora, minuto, 0, DateTimeKind.Utc).AddHours(5);

    [Fact]
    public void TheCalendarUsedByTheTestsIsWhatItSays() =>
        Assert.Equal(DayOfWeek.Monday, new DateTime(2026, 12, 14).DayOfWeek);

    [Theory]
    [InlineData(14, 10, 2, 14, 12)] // Monday 10:00 + 2 h, same day
    [InlineData(14, 16, 2, 15, 9)]  // Monday 16:00 + 2 h: one hour left today, one tomorrow
    public void Sumar_CountsOnlyWorkingHours(int dia, int hora, int horas, int diaEsperado, int horaEsperada)
    {
        Assert.Equal(Local(diaEsperado, horaEsperada), _sut.Sumar(Local(dia, hora), TimeSpan.FromHours(horas)));
    }

    [Fact]
    public void Sumar_OverTheWeekend_ResumesOnMonday()
    {
        // Friday 18 Dec 16:00 + 2 h -> Monday 21 Dec 09:00
        Assert.Equal(Local(21, 9), _sut.Sumar(Local(18, 16), TimeSpan.FromHours(2)));
    }

    [Fact]
    public void Sumar_FromOutsideWorkingHours_StartsAtTheNextOpening()
    {
        Assert.Equal(Local(14, 9), _sut.Sumar(Local(14, 6), TimeSpan.FromHours(1)));   // before opening
        Assert.Equal(Local(15, 9), _sut.Sumar(Local(14, 20), TimeSpan.FromHours(1)));  // after closing
        Assert.Equal(Local(21, 9), _sut.Sumar(Local(19, 10), TimeSpan.FromHours(1)));  // Saturday
    }

    [Fact]
    public void Sumar_AFullWorkingDay_IsNineHoursWithTheDefaultSchedule()
    {
        Assert.Equal(Local(15, 10), _sut.Sumar(Local(14, 10), TimeSpan.FromHours(9)));
        Assert.Equal(Local(14, 17), _sut.Sumar(Local(14, 10), TimeSpan.FromHours(7))); // lands exactly on closing time
    }

    [Fact]
    public void Sumar_ZeroOrNegative_ReturnsTheStartUnchanged()
    {
        var inicio = Local(19, 10); // a Saturday
        Assert.Equal(inicio, _sut.Sumar(inicio, TimeSpan.Zero));
    }

    [Fact]
    public void Sumar_SkipsHolidays()
    {
        var sut = new HorarioLaboral(new HorarioLaboralOptions { Festivos = ["2026-12-15"] }); // Tuesday off
        Assert.Equal(Local(16, 9), sut.Sumar(Local(14, 16), TimeSpan.FromHours(2)));
    }

    [Fact]
    public void Sumar_HonoursACustomScheduleAndOffset()
    {
        var sut = new HorarioLaboral(new HorarioLaboralOptions
        {
            Inicio = TimeSpan.FromHours(9), Fin = TimeSpan.FromHours(13), Dias = [DayOfWeek.Saturday], UtcOffset = TimeSpan.Zero
        });
        // Only Saturdays 09:00-13:00 UTC: Monday 14 Dec 10:00 UTC + 5 h = Saturday 19 Dec 09:00 + 5 h of work -> Sat 19 Dec 13:00 holds 4 h, rest on Sat 26
        var desde = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc), sut.Sumar(desde, TimeSpan.FromHours(5)));
    }

    [Fact]
    public void Entre_CountsWorkingTimeOnly()
    {
        Assert.Equal(TimeSpan.FromHours(9), _sut.Entre(Local(14, 10), Local(15, 10)));      // 7 h Monday + 2 h Tuesday
        Assert.Equal(TimeSpan.FromHours(3), _sut.Entre(Local(18, 16), Local(21, 10)));      // Friday 1 h + Monday 2 h
        Assert.Equal(TimeSpan.Zero, _sut.Entre(Local(19, 8), Local(20, 18)));               // weekend
        Assert.Equal(TimeSpan.Zero, _sut.Entre(Local(14, 12), Local(14, 11)));              // backwards
        Assert.Equal(TimeSpan.FromHours(2), _sut.Entre(Local(14, 6), Local(14, 10)));       // before opening does not count
    }

    [Fact]
    public void SumarAndEntre_AreInverseOfEachOther()
    {
        var inicio = Local(16, 11, 30);
        var duracion = TimeSpan.FromHours(30);
        Assert.Equal(duracion, _sut.Entre(inicio, _sut.Sumar(inicio, duracion)));
    }

    [Theory]
    [InlineData(17, 8)]   // end before start
    [InlineData(8, 25)]   // end after the day
    public void InvalidHours_AreRejected(int inicio, int fin) =>
        Assert.Throws<ArgumentException>(() => new HorarioLaboral(new HorarioLaboralOptions
        {
            Inicio = TimeSpan.FromHours(inicio), Fin = TimeSpan.FromHours(fin)
        }));

    [Fact]
    public void InvalidHoliday_IsRejected() =>
        Assert.Throws<ArgumentException>(() => new HorarioLaboral(new HorarioLaboralOptions { Festivos = ["mañana"] }));
}
