using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class SincronizadorDeAvisosTests
{
    private readonly INotificacionRepository _repo = Substitute.For<INotificacionRepository>();
    private readonly IRealtimeNotifier _notificador = Substitute.For<IRealtimeNotifier>();
    private readonly SincronizadorDeAvisos _sut = new();

    /// <summary>What is in the table: the repository answers the way the database would for "id above n".</summary>
    private void Tabla(params (int Id, int UsuarioId)[] filas)
    {
        _repo.UltimoIdAsync().Returns(_ => filas.Length == 0 ? 0 : filas.Max(f => f.Id));
        _repo.GetRecientesAsync(Arg.Any<int>()).Returns(c => (IReadOnlyList<(int, int)>)filas.Where(f => f.Id > c.Arg<int>()).ToList());
    }

    [Fact]
    public async Task TheFirstLook_OnlyMarksWhereNewStarts_SoOldNoticesAreNotAnnounced()
    {
        Tabla((1, 10), (2, 11));

        Assert.Equal(0, await _sut.SincronizarAsync(_repo, _notificador));

        await _notificador.DidNotReceiveWithAnyArgs().NuevaNotificacionAsync(default);
    }

    [Fact]
    public async Task NewNoticesTellTheirAddressee_OncePerPerson_AndNeverTwice()
    {
        Tabla((1, 10));
        await _sut.SincronizarAsync(_repo, _notificador);

        Tabla((1, 10), (2, 11), (3, 11), (4, 12));
        Assert.Equal(2, await _sut.SincronizarAsync(_repo, _notificador));
        await _notificador.Received(1).NuevaNotificacionAsync(11);
        await _notificador.Received(1).NuevaNotificacionAsync(12);

        _notificador.ClearReceivedCalls();
        Assert.Equal(0, await _sut.SincronizarAsync(_repo, _notificador));
        await _notificador.DidNotReceiveWithAnyArgs().NuevaNotificacionAsync(default);
    }

    [Fact]
    public async Task ANoticeThatCommitsAfterALaterOne_IsStillAnnounced()
    {
        Tabla((1, 10));
        await _sut.SincronizarAsync(_repo, _notificador);

        // Ids 3 and 4 are visible; 2 was handed out first but commits later.
        Tabla((1, 10), (3, 11), (4, 12));
        await _sut.SincronizarAsync(_repo, _notificador);
        _notificador.ClearReceivedCalls();

        Tabla((1, 10), (2, 13), (3, 11), (4, 12));
        await _sut.SincronizarAsync(_repo, _notificador);

        await _notificador.Received(1).NuevaNotificacionAsync(13);
        await _notificador.DidNotReceive().NuevaNotificacionAsync(11);
    }

    [Fact]
    public async Task WhatIsAnnouncedIsForgottenOnceItLeavesTheWindow_SoMemoryDoesNotGrow()
    {
        Tabla((1, 10));
        await _sut.SincronizarAsync(_repo, _notificador);

        var filas = new List<(int, int)> { (1, 10) };
        for (var id = 2; id <= 1000; id++)
        {
            filas.Add((id, 10 + id % 3));
            Tabla(filas.ToArray());
            await _sut.SincronizarAsync(_repo, _notificador);
        }

        // Everything but the window was asked for from the right place on: not from the start every time.
        await _repo.Received().GetRecientesAsync(Arg.Is<int>(desde => desde >= 800));
    }

    [Fact]
    public async Task NothingNew_NobodyIsTold()
    {
        Tabla((1, 10), (2, 11));
        await _sut.SincronizarAsync(_repo, _notificador);

        Assert.Equal(0, await _sut.SincronizarAsync(_repo, _notificador));
    }
}
