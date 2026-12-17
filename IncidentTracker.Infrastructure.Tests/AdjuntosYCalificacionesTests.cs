using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Mapping;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace IncidentTracker.Infrastructure.Tests;

/// <summary>Attachments, article ratings, user preferences, the SLA pause and the reports, against a real (SQLite) database.</summary>
public sealed class AdjuntosYCalificacionesTests : IDisposable
{
    private readonly TestDb _testDb = new();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02];

    public void Dispose() => _testDb.Dispose();

    private (int SolicitanteId, int OtroId, int TecnicoId, int CatalogoId) Escenario()
    {
        using var db = _testDb.NewContext();
        var solicitante = _testDb.AddUsuario(db, "Ulises");
        var otro = _testDb.AddUsuario(db, "Olga");
        var tecnico = _testDb.AddUsuario(db, "Tomas", _testDb.AddRolSoporte(db, NivelSoporte.Tecnico));
        var catalogo = _testDb.AddCatalogo(db, solicitante);
        return (solicitante.Id, otro.Id, tecnico.Id, catalogo.Id);
    }

    private TicketService NewTicketService(ApplicationDbContext db)
    {
        var tickets = new TicketRepository(db);
        var usuarios = new UsuarioRepository(db);
        var notifications = new NotificationService(
            new NotificacionRepository(db), tickets, usuarios, new RolRepository(db), NullLogger<NotificationService>.Instance);
        return new TicketService(tickets, usuarios, new CatalogoServicioRepository(db), notifications,
            new CreateTicketDtoValidator(), new EfUnitOfWork(db), new SlaRepository(db), new HorarioLaboral());
    }

    // ---------- Adjuntos ----------

    [Fact]
    public async Task Attachments_AreStoredAndListedWithoutTheirBytes_AndDownloadedWithThem()
    {
        var (solicitante, _, _, catalogo) = Escenario();
        int ticketId;
        using (var db = _testDb.NewContext())
            ticketId = _testDb.AddTicket(db, db.Usuarios.Find(solicitante)!, db.CatalogosServicio.Find(catalogo)!).Id;

        UsuarioDto actor;
        using (var db = _testDb.NewContext())
            actor = new UsuarioRepository(db).GetByIdAsync(solicitante).Result!.ToDto();

        using (var db = _testDb.NewContext())
        {
            var servicio = new AdjuntoService(new AdjuntoRepository(db), new TicketRepository(db), new EfUnitOfWork(db));
            var creado = await servicio.SubirAsync(actor, ticketId, "captura.png", new MemoryStream(Png));
            Assert.True(creado.Id > 0);
        }

        using (var db = _testDb.NewContext())
        {
            var servicio = new AdjuntoService(new AdjuntoRepository(db), new TicketRepository(db), new EfUnitOfWork(db));
            var lista = (await servicio.ListarAsync(actor, ticketId)).ToList();
            var adjunto = Assert.Single(lista);
            Assert.Equal("captura.png", adjunto.NombreArchivo);
            Assert.Equal(Png.Length, adjunto.Tamano);
            Assert.StartsWith("Ulises", adjunto.SubidoPorNombre);

            var archivo = await servicio.DescargarAsync(actor, ticketId, adjunto.Id);
            Assert.Equal(Png, archivo!.Contenido);
            Assert.Equal("image/png", archivo.TipoContenido);

            // The list query never reads the bytes.
            var meta = (await new AdjuntoRepository(db).GetByTicketAsync(ticketId, true)).Single();
            Assert.Empty(meta.Contenido);
        }

        using (var db = _testDb.NewContext())
        {
            var historial = db.HistorialTickets.Where(h => h.TicketId == ticketId).Select(h => h.Descripcion).ToList();
            Assert.Contains("Adjunto agregado: captura.png", historial);
        }
    }

    [Fact]
    public async Task CommentFiles_FollowTheirComment_HideInternalNotesFromTheRequester_AndGoWithTheTicket()
    {
        var (solicitante, _, tecnico, catalogo) = Escenario();
        int ticketId;
        using (var db = _testDb.NewContext())
            ticketId = _testDb.AddTicket(db, db.Usuarios.Find(solicitante)!, db.CatalogosServicio.Find(catalogo)!).Id;

        (ComentarioService Comentarios, AdjuntoService Adjuntos) Servicios(ApplicationDbContext db)
        {
            var tickets = new TicketRepository(db);
            var notificaciones = new NotificationService(
                new NotificacionRepository(db), tickets, new UsuarioRepository(db), new RolRepository(db), NullLogger<NotificationService>.Instance);
            var uow = new EfUnitOfWork(db);
            return (new ComentarioService(new ComentarioRepository(db), tickets, notificaciones, uow, new AdjuntoRepository(db)),
                    new AdjuntoService(new AdjuntoRepository(db), tickets, uow));
        }

        UsuarioDto Actor(ApplicationDbContext db, int id) => new UsuarioRepository(db).GetByIdAsync(id).Result!.ToDto();

        // The requester comments with a screenshot; support leaves an internal note with a log.
        using (var db = _testDb.NewContext())
            await Servicios(db).Comentarios.AgregarAsync(ticketId, solicitante, "Mira la captura", false, [new("captura.png", Png)]);
        using (var db = _testDb.NewContext())
            await Servicios(db).Comentarios.AgregarAsync(ticketId, tecnico, "Log del servidor", true, [new("servidor.log", [65, 66, 67])]);

        int publico, interno;
        using (var db = _testDb.NewContext())
        {
            var (_, adjuntos) = Servicios(db);
            var delSolicitante = (await adjuntos.ListarAsync(Actor(db, solicitante), ticketId)).ToList();
            var deSoporte = (await adjuntos.ListarAsync(Actor(db, tecnico), ticketId)).ToList();

            Assert.Equal(new[] { "captura.png" }, delSolicitante.Select(a => a.NombreArchivo));
            Assert.Equal(new[] { "captura.png", "servidor.log" }, deSoporte.Select(a => a.NombreArchivo));
            Assert.All(deSoporte, a => Assert.NotNull(a.ComentarioId));
            publico = deSoporte.Single(a => a.NombreArchivo == "captura.png").Id;
            interno = deSoporte.Single(a => a.NombreArchivo == "servidor.log").Id;

            // The download follows the same rule, and the file is deleted only by someone who can see it.
            Assert.NotNull(await adjuntos.DescargarAsync(Actor(db, solicitante), ticketId, publico));
            Assert.Null(await adjuntos.DescargarAsync(Actor(db, solicitante), ticketId, interno));
            Assert.Equal([65, 66, 67], (await adjuntos.DescargarAsync(Actor(db, tecnico), ticketId, interno))!.Contenido);
            await Assert.ThrowsAsync<DomainException>(() => adjuntos.EliminarAsync(Actor(db, solicitante), ticketId, interno));
        }

        // A refused file leaves neither the comment nor the other files behind.
        using (var db = _testDb.NewContext())
        {
            await Assert.ThrowsAsync<DomainException>(() => Servicios(db).Comentarios.AgregarAsync(
                ticketId, solicitante, "No se guarda", false, [new("bien.png", Png), new("falso.png", [1, 2, 3])]));
        }
        using (var db = _testDb.NewContext())
        {
            Assert.Equal(2, db.ComentariosTicket.Count(c => c.TicketId == ticketId));
            Assert.Equal(2, db.AdjuntosTicket.Count(a => a.TicketId == ticketId));
            Assert.Contains("Comentario agregado con 1 archivo(s)", db.HistorialTickets.Where(h => h.TicketId == ticketId).Select(h => h.Descripcion));
            Assert.Contains("Nota interna agregada con 1 archivo(s)", db.HistorialTickets.Where(h => h.TicketId == ticketId).Select(h => h.Descripcion));
        }

        // Deleting the ticket takes its comments and their files with it.
        using (var db = _testDb.NewContext())
        {
            db.Tickets.Remove(db.Tickets.Find(ticketId)!);
            db.SaveChanges();
        }
        using (var db = _testDb.NewContext())
        {
            Assert.Empty(db.ComentariosTicket.Where(c => c.TicketId == ticketId));
            Assert.Empty(db.AdjuntosTicket.Where(a => a.TicketId == ticketId));
        }
    }

    [Fact]
    public async Task Attachments_AreRemovedByTheirUploader_AndWithTheTicketsDeletion()
    {
        var (solicitante, otro, _, catalogo) = Escenario();
        int ticketId, adjuntoId;
        using (var db = _testDb.NewContext())
        {
            var ticket = _testDb.AddTicket(db, db.Usuarios.Find(solicitante)!, db.CatalogosServicio.Find(catalogo)!);
            ticketId = ticket.Id;
            var adjunto = new AdjuntoTicket { TicketId = ticketId, SubidoPorId = solicitante, NombreArchivo = "a.txt", TipoContenido = "text/plain", Tamano = 1, Contenido = [65] };
            db.AdjuntosTicket.Add(adjunto);
            db.SaveChanges();
            adjuntoId = adjunto.Id;
        }

        using (var db = _testDb.NewContext())
        {
            var servicio = new AdjuntoService(new AdjuntoRepository(db), new TicketRepository(db), new EfUnitOfWork(db));
            var yo = new UsuarioRepository(db).GetByIdAsync(solicitante).Result!.ToDto();
            var otroUsuario = new UsuarioRepository(db).GetByIdAsync(otro).Result!.ToDto();

            await Assert.ThrowsAsync<TicketValidationException>(() => servicio.EliminarAsync(otroUsuario, ticketId, adjuntoId)); // cannot even see the ticket
            await servicio.EliminarAsync(yo, ticketId, adjuntoId);
        }

        using var verificacion = _testDb.NewContext();
        Assert.Empty(verificacion.AdjuntosTicket);
    }

    // ---------- Calificaciones ----------

    [Fact]
    public async Task Ratings_AreAveraged_AndASecondRatingReplacesTheFirst()
    {
        var (solicitante, otro, tecnico, _) = Escenario();
        int articuloId;
        using (var db = _testDb.NewContext())
        {
            var a = new ArticuloBDC { Titulo = "Reiniciar", Contenido = "x", PalabrasClave = "x", Categoria = "Red", AutorId = tecnico };
            db.ArticulosBDC.Add(a);
            db.SaveChanges();
            articuloId = a.Id;
        }

        using (var db = _testDb.NewContext())
        {
            var repo = new ArticuloBDCRepository(db);
            await repo.CalificarAsync(articuloId, solicitante, 5);
            await repo.CalificarAsync(articuloId, otro, 2);
        }
        using (var db = _testDb.NewContext())
        {
            var a = (await new ArticuloBDCRepository(db).GetByIdAsync(articuloId))!;
            Assert.Equal(3.5, a.CalificacionPromedio);
            Assert.Equal(2, a.NumeroCalificaciones);
        }

        // Rating again replaces: still two ratings.
        using (var db = _testDb.NewContext())
            await new ArticuloBDCRepository(db).CalificarAsync(articuloId, otro, 4);
        using (var db = _testDb.NewContext())
        {
            var repo = new ArticuloBDCRepository(db);
            var a = (await repo.GetByIdAsync(articuloId))!;
            Assert.Equal(4.5, a.CalificacionPromedio);
            Assert.Equal(2, a.NumeroCalificaciones);
            Assert.Equal(4, await repo.GetCalificacionAsync(articuloId, otro));
            Assert.Null(await repo.GetCalificacionAsync(articuloId, tecnico));
        }
    }

    [Fact]
    public async Task RatingThroughTheService_ReturnsTheFreshAverage_EvenWithinOneContext()
    {
        var (solicitante, otro, tecnico, _) = Escenario();
        int articuloId;
        using (var db = _testDb.NewContext())
        {
            var a = new ArticuloBDC { Titulo = "Reiniciar", Contenido = "x", PalabrasClave = "x", Categoria = "Red", AutorId = tecnico };
            db.ArticulosBDC.Add(a);
            db.SaveChanges();
            articuloId = a.Id;
        }

        // One context for the whole call, like a web request: the article is read before and after the rating.
        using var contexto = _testDb.NewContext();
        var servicio = new ConocimientoService(new ArticuloBDCRepository(contexto), NewTicketService(contexto), new SaveArticuloDtoValidator(), new EfUnitOfWork(contexto));
        var yo = new UsuarioDto { Id = solicitante, TiposRol = [TipoRol.Solicitante] };
        var elOtro = new UsuarioDto { Id = otro, TiposRol = [TipoRol.Solicitante] };

        var primero = await servicio.CalificarAsync(yo, articuloId, 5);
        Assert.Equal(5.0, primero.CalificacionPromedio);
        Assert.Equal(1, primero.NumeroCalificaciones);

        var segundo = await servicio.CalificarAsync(elOtro, articuloId, 2);
        Assert.Equal(3.5, segundo.CalificacionPromedio);
        Assert.Equal(2, segundo.NumeroCalificaciones);
        Assert.Equal(2, segundo.MiCalificacion);
    }

    [Fact]
    public async Task DeletingAnArticle_DeletesItsRatings()
    {
        var (solicitante, _, tecnico, _) = Escenario();
        int articuloId;
        using (var db = _testDb.NewContext())
        {
            var a = new ArticuloBDC { Titulo = "Reiniciar", Contenido = "x", PalabrasClave = "x", Categoria = "Red", AutorId = tecnico };
            db.ArticulosBDC.Add(a);
            db.SaveChanges();
            articuloId = a.Id;
        }
        using (var db = _testDb.NewContext())
            await new ArticuloBDCRepository(db).CalificarAsync(articuloId, solicitante, 5);
        using (var db = _testDb.NewContext())
            await new ArticuloBDCRepository(db).DeleteAsync(articuloId);

        using var verificacion = _testDb.NewContext();
        Assert.Empty(verificacion.CalificacionesArticulo);
    }

    // ---------- Preferencias ----------

    [Fact]
    public void NewUsersWantEverything_AndPreferencesArePersisted()
    {
        var (solicitante, _, _, _) = Escenario();
        using (var db = _testDb.NewContext())
        {
            var u = db.Usuarios.Find(solicitante)!;
            Assert.True(u.NotificarPorCorreo);
            Assert.Equal(CategoriaNotificacion.Ninguna, u.SinAviso);
            Assert.Equal(CategoriaNotificacion.Ninguna, u.SinCorreo);
            u.NotificarPorCorreo = false;
            u.SinAviso = CategoriaNotificacion.Comentarios;
            u.SinCorreo = CategoriaNotificacion.Resolucion;
            db.SaveChanges();
        }

        using var lectura = _testDb.NewContext();
        var guardado = lectura.Usuarios.Find(solicitante)!;
        Assert.False(guardado.NotificarPorCorreo);
        Assert.Equal(CategoriaNotificacion.Comentarios, guardado.SinAviso);
        Assert.Equal(CategoriaNotificacion.Resolucion, guardado.SinCorreo);
    }

    // ---------- Pausa del SLA ----------

    [Fact]
    public async Task APausedTicket_IsNotFlaggedByTheMonitor_AndItsDeadlineMovesWhenItResumes()
    {
        var (solicitante, _, tecnico, catalogo) = Escenario();
        int ticketId;
        using (var db = _testDb.NewContext())
            ticketId = (await NewTicketService(db).CreateAsync(new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = catalogo }, solicitante)).Id;

        using (var db = _testDb.NewContext())
            await NewTicketService(db).CambiarEstadoAsync(ticketId, EstadoTicket.PendienteUsuario, tecnico);

        // Its deadline passes while it waits for the requester.
        var vencia = DateTime.UtcNow.AddMinutes(-5);
        using (var db = _testDb.NewContext())
        {
            var t = db.Tickets.Find(ticketId)!;
            Assert.NotNull(t.FechaInicioPausaSla);
            t.FechaVencimientoSLA = vencia;
            t.FechaVencimientoRespuesta = vencia;
            t.FechaInicioPausaSla = DateTime.UtcNow.AddMinutes(-30);
            db.SaveChanges();
        }

        using (var db = _testDb.NewContext())
            await NewTicketService(db).ProcesarTicketsVencidosAsync();
        using (var db = _testDb.NewContext())
        {
            Assert.DoesNotContain(db.Notificaciones, n => n.TicketId == ticketId && n.Mensaje.Contains("SLA"));
            Assert.False(db.Tickets.Find(ticketId)!.SlaVencidoNotificado);
        }

        // The requester answers: the 30 minutes waited are given back.
        using (var db = _testDb.NewContext())
            await NewTicketService(db).CambiarEstadoAsync(ticketId, EstadoTicket.EnProgreso, tecnico);
        using (var db = _testDb.NewContext())
        {
            var t = db.Tickets.Find(ticketId)!;
            Assert.Null(t.FechaInicioPausaSla);
            Assert.InRange((t.FechaVencimientoSLA!.Value - vencia).TotalMinutes, 29, 31);
            Assert.True(t.FechaVencimientoSLA > DateTime.UtcNow); // no longer expired
        }

        using (var db = _testDb.NewContext())
            await NewTicketService(db).ProcesarTicketsVencidosAsync();
        using (var db = _testDb.NewContext())
            Assert.False(db.Tickets.Find(ticketId)!.SlaVencidoNotificado);
    }

    // ---------- Reportes ----------

    [Fact]
    public async Task Report_OnlyCoversTicketsOpenedInThePeriod_WithTheirServiceAndAgent()
    {
        var (solicitante, _, tecnico, catalogo) = Escenario();
        int dentro, fuera;
        using (var db = _testDb.NewContext())
        {
            var creador = db.Usuarios.Find(solicitante)!;
            var servicio = db.CatalogosServicio.Find(catalogo)!;
            var asignado = db.Usuarios.Find(tecnico)!;
            var a = _testDb.AddTicket(db, creador, servicio, EstadoTicket.Asignado, asignado);
            var b = _testDb.AddTicket(db, creador, servicio, EstadoTicket.Asignado, asignado);
            a.FechaCreacion = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);
            b.FechaCreacion = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
            db.SaveChanges();
            fuera = a.Id;
            dentro = b.Id;
        }

        using var lectura = _testDb.NewContext();
        var spoc = new UsuarioDto { Id = 1, TiposRol = [TipoRol.SPOC] };
        var reporte = await new ReporteService(new TicketRepository(lectura))
            .GenerarAsync(spoc, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal(1, reporte.Total);
        Assert.Contains(reporte.PorAgente, f => f.Nombre.StartsWith("Tomas"));
        Assert.Single(reporte.PorServicio);
        Assert.NotEqual(fuera, dentro);
    }

    // ---------- External file store ----------

    [Fact]
    public async Task Store_FilesGoToTheFolder_AreDownloadedFromIt_AndExistingOnesCanBeMoved()
    {
        var (solicitante, _, _, catalogo) = Escenario();
        int ticketId;
        using (var db = _testDb.NewContext())
            ticketId = _testDb.AddTicket(db, db.Usuarios.Find(solicitante)!, db.CatalogosServicio.Find(catalogo)!).Id;
        UsuarioDto actor;
        using (var db = _testDb.NewContext())
            actor = new UsuarioRepository(db).GetByIdAsync(solicitante).Result!.ToDto();

        var carpeta = Directory.CreateTempSubdirectory("it-almacen-");
        try
        {
            var almacen = new Almacenamiento.AlmacenEnCarpeta(
                Microsoft.Extensions.Options.Options.Create(new Almacenamiento.AlmacenOptions { Provider = "Folder", Path = carpeta.FullName }),
                NullLogger<Almacenamiento.AlmacenEnCarpeta>.Instance);
            AdjuntoService Servicio(ApplicationDbContext db, bool conAlmacen) =>
                new(new AdjuntoRepository(db), new TicketRepository(db), new EfUnitOfWork(db), null, conAlmacen ? almacen : null);

            // One file from before the store existed, in the database; one uploaded with the store on.
            int antiguo, nuevo;
            using (var db = _testDb.NewContext())
                antiguo = (await Servicio(db, false).SubirAsync(actor, ticketId, "antiguo.png", new MemoryStream(Png))).Id;
            using (var db = _testDb.NewContext())
                nuevo = (await Servicio(db, true).SubirAsync(actor, ticketId, "nuevo.png", new MemoryStream(Png))).Id;

            using (var db = _testDb.NewContext())
            {
                var fila = db.AdjuntosTicket.Single(a => a.Id == nuevo);
                Assert.NotNull(fila.ClaveAlmacen);
                Assert.Empty(fila.Contenido);
                Assert.Equal(Png.Length, fila.Tamano);
                Assert.Equal(Png, File.ReadAllBytes(Path.Combine(carpeta.FullName, fila.ClaveAlmacen!)));
                Assert.Null(db.AdjuntosTicket.Single(a => a.Id == antiguo).ClaveAlmacen);

                Assert.Equal(Png, (await Servicio(db, true).DescargarAsync(actor, ticketId, nuevo))!.Contenido);
                Assert.Equal(Png, (await Servicio(db, true).DescargarAsync(actor, ticketId, antiguo))!.Contenido);
            }

            // Moving takes the old one out of the database; running it again finds nothing left.
            using (var db = _testDb.NewContext())
            {
                var mover = new Almacenamiento.MovedorDeAdjuntos(db, almacen, NullLogger<Almacenamiento.MovedorDeAdjuntos>.Instance);
                Assert.Equal(1, await mover.MoverAsync());
                Assert.Equal(0, await mover.MoverAsync());
            }
            using (var db = _testDb.NewContext())
            {
                var fila = db.AdjuntosTicket.Single(a => a.Id == antiguo);
                Assert.NotNull(fila.ClaveAlmacen);
                Assert.Empty(fila.Contenido);
                Assert.Equal(Png, (await Servicio(db, true).DescargarAsync(actor, ticketId, antiguo))!.Contenido);
                Assert.Equal(2, carpeta.GetFiles("*", SearchOption.AllDirectories).Length);
            }

            // Deleting removes the row and then the file.
            using (var db = _testDb.NewContext())
                await Servicio(db, true).EliminarAsync(actor, ticketId, nuevo);
            Assert.Single(carpeta.GetFiles("*", SearchOption.AllDirectories));
            using (var db = _testDb.NewContext())
                Assert.Null(await Servicio(db, true).DescargarAsync(actor, ticketId, nuevo));
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }
}
