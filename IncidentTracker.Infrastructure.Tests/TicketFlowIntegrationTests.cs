using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace IncidentTracker.Infrastructure.Tests;

/// <summary>The real services on the real repositories (SQLite), one DbContext per operation like the web app does.</summary>
public sealed class TicketFlowIntegrationTests : IDisposable
{
    private readonly TestDb _testDb = new();

    public void Dispose() => _testDb.Dispose();

    /// <summary>What the DI scope builds for one request.</summary>
    private Scope NewScope()
    {
        var db = _testDb.NewContext();
        var tickets = new TicketRepository(db);
        var usuarios = new UsuarioRepository(db);
        var notifications = new NotificationService(
            new NotificacionRepository(db), tickets, usuarios, new RolRepository(db), NullLogger<NotificationService>.Instance);
        var service = new TicketService(tickets, usuarios, new CatalogoServicioRepository(db), notifications, new CreateTicketDtoValidator());
        return new Scope(service, db);
    }

    private sealed class Scope(TicketService service, ApplicationDbContext db) : IDisposable
    {
        public TicketService Service => service;
        public void Dispose() => db.Dispose();
    }

    private int Carga(int usuarioId)
    {
        using var db = _testDb.NewContext();
        return db.Usuarios.Find(usuarioId)!.CargaTrabajoActual;
    }

    [Fact]
    public async Task FullLifecycle_KeepsEveryAgentsWorkloadConsistent()
    {
        int tecnico1, tecnico2, experto, solicitante, catalogoId;
        using (var db = _testDb.NewContext())
        {
            var rolTecnico = _testDb.AddRolSoporte(db, NivelSoporte.Tecnico);
            var rolExperto = _testDb.AddRolSoporte(db, NivelSoporte.Experto);
            tecnico1 = _testDb.AddUsuario(db, "Tomas", rolTecnico).Id;
            tecnico2 = _testDb.AddUsuario(db, "Teresa", rolTecnico, carga: 1).Id; // busier, so Tomas goes first
            experto = _testDb.AddUsuario(db, "Emilio", rolExperto).Id;
            var req = _testDb.AddUsuario(db, "Ulises");
            solicitante = req.Id;
            catalogoId = _testDb.AddCatalogo(db, req, horasSla: 8).Id;
        }

        // 1. Create: goes to the least-loaded first-tier agent.
        TicketDto creado;
        using (var scope = NewScope())
            creado = await scope.Service.CreateAsync(new CreateTicketDto { Titulo = "Sin red", Descripcion = "No hay conexion", CatalogoServicioId = catalogoId, Prioridad = PrioridadTicket.Alta }, solicitante);

        Assert.Equal(EstadoTicket.Asignado, creado.Estado);
        Assert.Equal(tecnico1, creado.UsuarioAsignadoId);
        Assert.Equal("Tomas", creado.UsuarioAsignadoNombre!.Split(' ')[0]);
        Assert.Equal(1, Carga(tecnico1));
        Assert.Equal(1, Carga(tecnico2));

        // 2. Escalate: the first-tier agent is released, the expert takes it.
        using (var scope = NewScope())
            await scope.Service.EscalarAsync(creado.Id, tecnico1, "no se resuelve");

        Assert.Equal(0, Carga(tecnico1));
        Assert.Equal(1, Carga(experto));

        // 3. Resolve, then close: the expert's load is released exactly once.
        using (var scope = NewScope())
            await scope.Service.ResolverAsync(creado.Id, "se cambió el switch", experto);
        Assert.Equal(0, Carga(experto));

        using (var scope = NewScope())
            await scope.Service.CerrarAsync(creado.Id, solicitante);
        Assert.Equal(0, Carga(experto));

        // 4. What was stored.
        using (var scope = NewScope())
        {
            var final = (await scope.Service.GetByIdAsync(creado.Id))!;
            Assert.Equal(EstadoTicket.Cerrado, final.Estado);
            Assert.Equal(NivelSoporte.Experto, final.NivelActual);
            Assert.Equal(1, final.ContadorEscalamiento);
            Assert.Equal(
                new[] { TipoAccionTicket.Creacion, TipoAccionTicket.Asignacion, TipoAccionTicket.Escalamiento, TipoAccionTicket.Asignacion, TipoAccionTicket.Resolucion, TipoAccionTicket.Cierre },
                final.Historial.Select(h => h.Accion));
            Assert.Equal("Sistema", final.Historial[1].UsuarioNombre); // automatic assignment
        }

        // 5. The assignees were told.
        using var verificacion = _testDb.NewContext();
        Assert.Contains(verificacion.Notificaciones, n => n.UsuarioId == tecnico1 && n.TicketId == creado.Id);
        Assert.Contains(verificacion.Notificaciones, n => n.UsuarioId == experto && n.TicketId == creado.Id);
        Assert.Contains(verificacion.Notificaciones, n => n.UsuarioId == solicitante && n.Mensaje.Contains("resuelto"));
    }

    [Fact]
    public async Task ExpiredCriticalTicket_IsEscalatedBySlaProcessing_AsTheSystem()
    {
        int experto, creadorId, catalogoId;
        using (var db = _testDb.NewContext())
        {
            _testDb.AddUsuario(db, "Tomas", _testDb.AddRolSoporte(db, NivelSoporte.Tecnico));
            experto = _testDb.AddUsuario(db, "Emilio", _testDb.AddRolSoporte(db, NivelSoporte.Experto)).Id;
            var creador = _testDb.AddUsuario(db, "Ulises");
            creadorId = creador.Id;
            catalogoId = _testDb.AddCatalogo(db, creador).Id;
        }

        int ticketId;
        using (var scope = NewScope())
            ticketId = (await scope.Service.CreateAsync(new CreateTicketDto { Titulo = "Caída total", Descripcion = "Nada funciona", CatalogoServicioId = catalogoId, Prioridad = PrioridadTicket.Critica }, creadorId)).Id;

        // The deadline passes.
        using (var db = _testDb.NewContext())
        {
            var t = await db.Tickets.FindAsync(ticketId);
            t!.FechaVencimientoSLA = DateTime.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        using (var scope = NewScope())
            await scope.Service.ProcesarTicketsVencidosAsync();

        using var verificacion = _testDb.NewContext();
        var ticket = await verificacion.Tickets.FindAsync(ticketId);
        Assert.Equal(NivelSoporte.Experto, ticket!.NivelActual);
        Assert.Equal(experto, ticket.UsuarioAsignadoId);
        Assert.Null(verificacion.HistorialTickets.Single(h => h.TicketId == ticketId && h.Accion == TipoAccionTicket.Escalamiento).UsuarioId);
    }

    [Fact]
    public async Task RecurringProblems_AreFlaggedOnce_AndWithoutTouchingOtherRows()
    {
        int creadorId, catalogoId;
        using (var db = _testDb.NewContext())
        {
            var creador = _testDb.AddUsuario(db, "Ulises");
            creadorId = creador.Id;
            catalogoId = _testDb.AddCatalogo(db, creador).Id;
        }

        for (var i = 0; i < 3; i++)
            using (var scope = NewScope())
                await scope.Service.CreateAsync(new CreateTicketDto { Titulo = "Impresora atascada", Descripcion = "Atasco de papel en bandeja", CatalogoServicioId = catalogoId }, creadorId);

        using (var scope = NewScope())
            Assert.Equal(3, (await scope.Service.DetectarRecurrentesAsync()).Count());

        using var verificacion = _testDb.NewContext();
        Assert.All(verificacion.Tickets, t => Assert.True(t.EsRecurrente));
        Assert.Equal(0, verificacion.Usuarios.Find(creadorId)!.CargaTrabajoActual);

        // Second pass: nothing new to flag, so nobody is notified again.
        var avisos = verificacion.Notificaciones.Count();
        using (var scope = NewScope())
            await scope.Service.DetectarRecurrentesAsync();
        Assert.Equal(avisos, _testDb.NewContext().Notificaciones.Count());
    }
}
