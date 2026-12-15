using IncidentTracker.Infrastructure.Repositories;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class TicketRepositoryTests : IDisposable
{
    private readonly TestDb _testDb = new();

    public void Dispose() => _testDb.Dispose();

    [Fact]
    public async Task Create_LoadsCreatorAndCatalogNames_ForTheDto()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db, "Carla");
        var catalogo = _testDb.AddCatalogo(db, creador);

        using var otro = _testDb.NewContext();
        var creado = await new TicketRepository(otro).CreateAsync(new Ticket
        {
            Titulo = "Sin red",
            Descripcion = "No hay conexion",
            UsuarioCreadorId = creador.Id,
            CatalogoServicioId = catalogo.Id
        });

        Assert.True(creado.Id > 0);
        Assert.Equal("Carla", creado.UsuarioCreador.Nombres);
        Assert.Equal(catalogo.Nombre, creado.CatalogoServicio.Nombre);
    }

    [Fact]
    public async Task Update_AfterChangingTheAssignee_ReloadsTheAssigneeReference()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db, "Carla");
        var tecnico = _testDb.AddUsuario(db, "Tomas");
        var ticket = _testDb.AddTicket(db, creador, _testDb.AddCatalogo(db, creador));

        using var otro = _testDb.NewContext();
        var repo = new TicketRepository(otro);
        var cargado = await repo.GetByIdAsync(ticket.Id);
        Assert.Null(cargado!.UsuarioAsignado);

        cargado.UsuarioAsignadoId = tecnico.Id;
        cargado.Estado = EstadoTicket.Asignado;
        var actualizado = await repo.UpdateAsync(cargado);

        Assert.Equal("Tomas", actualizado.UsuarioAsignado?.Nombres);

        cargado.UsuarioAsignadoId = null;
        var sinAsignar = await repo.UpdateAsync(cargado);
        Assert.Null(sinAsignar.UsuarioAsignado);
    }

    [Fact]
    public async Task GetById_ReturnsTheHistoryOldestFirst_WithAuthors_AndAllowsSystemEntries()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db, "Carla");
        var ticket = _testDb.AddTicket(db, creador, _testDb.AddCatalogo(db, creador));
        var ahora = DateTime.UtcNow;
        db.HistorialTickets.AddRange(
            new HistorialTicket { TicketId = ticket.Id, UsuarioId = creador.Id, Accion = TipoAccionTicket.Creacion, Descripcion = "creado", FechaAccion = ahora.AddMinutes(-10) },
            new HistorialTicket { TicketId = ticket.Id, UsuarioId = null, Accion = TipoAccionTicket.Escalamiento, Descripcion = "auto", FechaAccion = ahora });
        db.SaveChanges();

        using var otro = _testDb.NewContext();
        var cargado = await new TicketRepository(otro).GetByIdAsync(ticket.Id);

        Assert.Equal(new[] { "creado", "auto" }, cargado!.Historial.Select(h => h.Descripcion));
        Assert.Equal("Carla", cargado.Historial[0].Usuario!.Nombres);
        Assert.Null(cargado.Historial[1].Usuario);
    }

    [Fact]
    public async Task Vencidos_ReturnsOnlyOpenTicketsPastTheirDeadline()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db);
        var catalogo = _testDb.AddCatalogo(db, creador);
        var pasado = DateTime.UtcNow.AddHours(-1);
        var vencido = _testDb.AddTicket(db, creador, catalogo, EstadoTicket.EnProgreso, venceSla: pasado);
        _testDb.AddTicket(db, creador, catalogo, EstadoTicket.Resuelto, venceSla: pasado);
        _testDb.AddTicket(db, creador, catalogo, EstadoTicket.Cerrado, venceSla: pasado);
        _testDb.AddTicket(db, creador, catalogo, EstadoTicket.Nuevo, venceSla: DateTime.UtcNow.AddHours(5));
        _testDb.AddTicket(db, creador, catalogo, EstadoTicket.Nuevo, venceSla: null);

        using var otro = _testDb.NewContext();
        var resultado = await new TicketRepository(otro).GetVencidosSLAAsync();

        Assert.Equal(vencido.Id, Assert.Single(resultado).Id);
    }

    [Fact]
    public async Task SinAsignar_ExcludesAssignedAndFinishedTickets()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db);
        var tecnico = _testDb.AddUsuario(db, "Tomas");
        var catalogo = _testDb.AddCatalogo(db, creador);
        var libre = _testDb.AddTicket(db, creador, catalogo);
        _testDb.AddTicket(db, creador, catalogo, EstadoTicket.Asignado, asignado: tecnico);
        _testDb.AddTicket(db, creador, catalogo, EstadoTicket.Cancelado);

        using var otro = _testDb.NewContext();
        var resultado = await new TicketRepository(otro).GetSinAsignarAsync();

        Assert.Equal(libre.Id, Assert.Single(resultado).Id);
    }

    [Fact]
    public async Task Listings_AreNotTracked_AndNewestFirst()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db);
        var catalogo = _testDb.AddCatalogo(db, creador);
        var primero = _testDb.AddTicket(db, creador, catalogo);
        var segundo = _testDb.AddTicket(db, creador, catalogo);

        using var otro = _testDb.NewContext();
        var resultado = (await new TicketRepository(otro).GetByUsuarioCreadorAsync(creador.Id)).ToList();

        Assert.Equal(new[] { segundo.Id, primero.Id }, resultado.Select(t => t.Id));
        Assert.Empty(otro.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ProblemasRelacionados_FindsTicketsWithTheSameFingerprint()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db);
        var catalogo = _testDb.AddCatalogo(db, creador);
        var a = _testDb.AddTicket(db, creador, catalogo, hash: "H1");
        var b = _testDb.AddTicket(db, creador, catalogo, hash: "H1");
        _testDb.AddTicket(db, creador, catalogo, hash: "H2");

        using var otro = _testDb.NewContext();
        var resultado = await new TicketRepository(otro).GetProblemasRelacionadosAsync("H1");

        Assert.Equal(new[] { a.Id, b.Id }.Order(), resultado.Select(t => t.Id).Order());
    }

    [Fact]
    public async Task Update_OfADetachedTicket_NeverOverwritesTheRelatedRows_ButInsertsNewHistory()
    {
        using var db = _testDb.NewContext();
        var creador = _testDb.AddUsuario(db, "Carla", carga: 0);
        var catalogo = _testDb.AddCatalogo(db, creador);
        var ticket = _testDb.AddTicket(db, creador, catalogo);

        // Load with navigations, untracked, like a listing does.
        using var lectura = _testDb.NewContext();
        var viejo = await new TicketRepository(lectura).GetAllAsync();
        var detached = viejo.Single();
        Assert.Empty(lectura.ChangeTracker.Entries());

        // Meanwhile somebody else changes the creator's workload.
        using var otro = _testDb.NewContext();
        await new UsuarioRepository(otro).ActualizarCargaTrabajoAsync(creador.Id, 5);

        detached.EsRecurrente = true;
        detached.Historial.Add(new HistorialTicket { TicketId = ticket.Id, Accion = TipoAccionTicket.Comentario, Descripcion = "nuevo" });
        using var escritura = _testDb.NewContext();
        await new TicketRepository(escritura).UpdateAsync(detached);

        using var verificacion = _testDb.NewContext();
        Assert.Equal(5, (await verificacion.Usuarios.FindAsync(creador.Id))!.CargaTrabajoActual); // not clobbered with the stale 0
        Assert.True((await verificacion.Tickets.FindAsync(ticket.Id))!.EsRecurrente);
        Assert.Single(verificacion.HistorialTickets.Where(h => h.TicketId == ticket.Id));
    }
}
