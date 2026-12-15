using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class ComentarioFlowTests : IDisposable
{
    private readonly TestDb _testDb = new();

    public void Dispose() => _testDb.Dispose();

    private Services NewServices()
    {
        var db = _testDb.NewContext();
        var tickets = new TicketRepository(db);
        var usuarios = new UsuarioRepository(db);
        var notifications = new NotificationService(
            new NotificacionRepository(db), tickets, usuarios, new RolRepository(db), NullLogger<NotificationService>.Instance);
        var uow = new EfUnitOfWork(db);
        var ticketService = new TicketService(tickets, usuarios, new CatalogoServicioRepository(db), notifications,
            new CreateTicketDtoValidator(), uow, new SlaRepository(db), new HorarioLaboral());
        return new Services(new ComentarioService(new ComentarioRepository(db), tickets, notifications, uow), ticketService, db);
    }

    private sealed class Services(ComentarioService comentarios, TicketService tickets, ApplicationDbContext db) : IDisposable
    {
        public ComentarioService Comentarios => comentarios;
        public TicketService Tickets => tickets;
        public void Dispose() => db.Dispose();
    }

    [Fact]
    public async Task Thread_KeepsOrder_HidesInternalNotes_AndStopsTheResponseClock()
    {
        int solicitante, tecnico, catalogoId;
        using (var db = _testDb.NewContext())
        {
            tecnico = _testDb.AddUsuario(db, "Tomas", _testDb.AddRolSoporte(db, NivelSoporte.Tecnico)).Id;
            var creador = _testDb.AddUsuario(db, "Ulises");
            solicitante = creador.Id;
            catalogoId = _testDb.AddCatalogo(db, creador).Id;
        }

        int ticketId;
        using (var s = NewServices())
        {
            ticketId = (await s.Tickets.CreateAsync(new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = catalogoId }, solicitante)).Id;
        }

        using (var s = NewServices())
        {
            await s.Comentarios.AgregarAsync(ticketId, solicitante, "Sigue sin funcionar", false);
        }
        using (var s = NewServices())
        {
            await s.Comentarios.AgregarAsync(ticketId, tecnico, "Revisar el cable (interno)", true);
            await s.Comentarios.AgregarAsync(ticketId, tecnico, "Estoy yendo al laboratorio", false);
        }

        using var lectura = NewServices();
        var publicos = (await lectura.Comentarios.ListarAsync(ticketId, incluirInternos: false)).ToList();
        var todos = (await lectura.Comentarios.ListarAsync(ticketId, incluirInternos: true)).ToList();

        Assert.Equal(new[] { "Sigue sin funcionar", "Estoy yendo al laboratorio" }, publicos.Select(c => c.Texto));
        Assert.Equal(3, todos.Count);
        Assert.StartsWith("Ulises", publicos[0].UsuarioNombre);

        using var verificacion = _testDb.NewContext();
        var ticket = await verificacion.Tickets.FindAsync(ticketId);
        Assert.NotNull(ticket!.FechaPrimeraRespuesta); // the public support answer
        Assert.Equal(3, verificacion.HistorialTickets.Count(h => h.TicketId == ticketId && h.Accion == TipoAccionTicket.Comentario));
        // The requester heard about the public answer, not about the internal note.
        Assert.Single(verificacion.Notificaciones, n => n.UsuarioId == solicitante && n.Mensaje.Contains("comentario"));
    }
}
