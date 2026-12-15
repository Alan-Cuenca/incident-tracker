using FluentValidation;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Mapping;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace IncidentTracker.Application.Services;

/// <summary>
/// Ticket use cases. Every operation that changes data runs inside <see cref="IUnitOfWork"/>: all its saves
/// (ticket, history, workload) commit or roll back together, and notifications go out only after the commit.
/// </summary>
public class TicketService : ITicketService
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly ICatalogoServicioRepository _catalogoRepository;
    private readonly INotificationService _notificationService;
    private readonly IValidator<CreateTicketDto> _createValidator;
    private readonly IUnitOfWork _uow;
    private readonly ISlaRepository _slaRepository;
    private readonly IHorarioLaboral _horario;

    public TicketService(
        ITicketRepository ticketRepository,
        IUsuarioRepository usuarioRepository,
        ICatalogoServicioRepository catalogoRepository,
        INotificationService notificationService,
        IValidator<CreateTicketDto> createValidator,
        IUnitOfWork unitOfWork,
        ISlaRepository slaRepository,
        IHorarioLaboral horario)
    {
        _horario = horario;
        _ticketRepository = ticketRepository;
        _usuarioRepository = usuarioRepository;
        _catalogoRepository = catalogoRepository;
        _notificationService = notificationService;
        _createValidator = createValidator;
        _uow = unitOfWork;
        _slaRepository = slaRepository;
    }

    public async Task<TicketDto?> GetByIdAsync(int id)
    {
        var ticket = await _ticketRepository.GetByIdAsync(id);
        return ticket?.ToDto();
    }

    public async Task<IEnumerable<TicketDto>> GetAllAsync()
    {
        var tickets = await _ticketRepository.GetAllAsync();
        return tickets.ToDtos();
    }

    public async Task<TicketDto> CreateAsync(CreateTicketDto createTicketDto, int usuarioCreadorId)
    {
        var validacion = await _createValidator.ValidateAsync(createTicketDto);
        if (!validacion.IsValid)
            throw new TicketValidationException(string.Join("; ", validacion.Errors.Select(e => e.ErrorMessage)));

        return await _uow.ExecuteAsync(async () =>
        {
            var catalogo = await _catalogoRepository.GetByIdAsync(createTicketDto.CatalogoServicioId);
            if (catalogo == null)
                throw new TicketValidationException("Catálogo de servicio no encontrado");

            var ticket = new Ticket
            {
                Titulo = createTicketDto.Titulo,
                Descripcion = createTicketDto.Descripcion,
                UsuarioCreadorId = usuarioCreadorId,
                CatalogoServicioId = createTicketDto.CatalogoServicioId,
                Prioridad = createTicketDto.Prioridad,
                Estado = EstadoTicket.Nuevo,
                NivelActual = NivelSoporte.Tecnico,
                HashProblema = GenerarHashProblema(createTicketDto.Titulo, createTicketDto.Descripcion)
            };

            // The SLA of the ticket's priority sets the deadlines; a priority without an SLA of its own
            // falls back to the SLA of the catalog service.
            var sla = await _slaRepository.GetActivoPorPrioridadAsync(ticket.Prioridad) ?? catalogo.SLA;
            ticket.UsaHorarioLaboral = sla.UsaHorarioLaboral;
            ticket.FechaVencimientoSLA = Plazo(ticket.FechaCreacion, TimeSpan.FromHours(sla.TiempoResolucionHoras), ticket.UsaHorarioLaboral);
            if (sla.TiempoRespuestaHoras > 0)
                ticket.FechaVencimientoRespuesta = Plazo(ticket.FechaCreacion, TimeSpan.FromHours(sla.TiempoRespuestaHoras), ticket.UsaHorarioLaboral);

            var ticketCreado = await _ticketRepository.CreateAsync(ticket);

            ticketCreado.Historial.Add(new HistorialTicket
            {
                TicketId = ticketCreado.Id,
                UsuarioId = usuarioCreadorId,
                Accion = TipoAccionTicket.Creacion,
                Descripcion = "Ticket creado"
            });

            await _ticketRepository.UpdateAsync(ticketCreado);

            // Hand the ticket to the least-loaded first-tier agent. With nobody available it stays
            // "Nuevo" and unassigned, so a SPOC can pick it up from the unassigned list.
            var agente = await _usuarioRepository.GetSiguienteParaAsignacionAsync(NivelSoporte.Tecnico);
            if (agente is not null)
                return await AsignarAsync(ticketCreado.Id, agente.Id, null);

            return ticketCreado.ToDto();
        });
    }

    public Task<TicketDto> AsignarAutomaticoAsync(int ticketId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        // Algoritmo de distribución equitativa (Round Robin + Carga menor)
        var usuarioDisponible = await _usuarioRepository.GetSiguienteParaAsignacionAsync(ticket.NivelActual);
        if (usuarioDisponible == null)
            throw new AsignacionException($"No hay usuarios disponibles para nivel {ticket.NivelActual}");

        // Automatic assignment is done by the system, not by the assignee.
        return await AsignarAsync(ticketId, usuarioDisponible.Id, null);
    });

    public Task<TicketDto> EscalarAsync(int ticketId, int? usuarioId, string motivo) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");
        EnsureAbierto(ticket);

        // Lógica de escalamiento: Técnico -> Experto -> Proveedor
        var siguienteNivel = ticket.NivelActual switch
        {
            NivelSoporte.Tecnico => NivelSoporte.Experto,
            NivelSoporte.Experto => NivelSoporte.Proveedor,
            NivelSoporte.Proveedor => throw new AsignacionException("No se puede escalar más allá del nivel de Proveedor"),
            _ => throw new AsignacionException("Nivel de soporte no válido")
        };

        var nivelAnterior = ticket.NivelActual;
        var asignadoAnterior = ticket.UsuarioAsignadoId;
        ticket.NivelActual = siguienteNivel;
        ticket.ContadorEscalamiento++;
        CambiarEstado(ticket, EstadoTicket.Escalado);
        ticket.UsuarioAsignadoId = null; // Se reasignará automáticamente
        RegistrarPrimeraRespuesta(ticket, usuarioId);

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Escalamiento,
            Descripcion = $"Escalado a nivel {siguienteNivel}: {motivo}",
            ValorAnterior = nivelAnterior.ToString(),
            ValorNuevo = siguienteNivel.ToString()
        });

        await _ticketRepository.UpdateAsync(ticket);

        // The previous assignee no longer owns this ticket.
        if (asignadoAnterior is int anterior)
            await _usuarioRepository.ActualizarCargaTrabajoAsync(anterior, -1);

        // Asignar automáticamente en el nuevo nivel
        var ticketAsignado = await AsignarAutomaticoAsync(ticketId);

        var nuevoAsignado = ticketAsignado.UsuarioAsignadoId!.Value;
        await _uow.AfterCommitAsync(() => _notificationService.EnviarNotificacionTicketEscaladoAsync(ticketId, nuevoAsignado));

        return ticketAsignado;
    });

    public Task<IEnumerable<TicketDto>> DetectarRecurrentesAsync() => _uow.ExecuteAsync(async () =>
    {
        var todosLosTickets = await _ticketRepository.GetAllAsync();
        var ticketsRecurrentes = new List<Ticket>();

        var gruposPorHash = todosLosTickets
            .Where(t => !string.IsNullOrEmpty(t.HashProblema))
            .GroupBy(t => t.HashProblema)
            .Where(g => g.Count() >= 3); // Considera recurrente si hay 3 o más

        foreach (var grupo in gruposPorHash)
        {
            foreach (var ticket in grupo)
            {
                if (!ticket.EsRecurrente)
                {
                    ticket.EsRecurrente = true;
                    await _ticketRepository.UpdateAsync(ticket);
                    var ticketId = ticket.Id;
                    await _uow.AfterCommitAsync(() => _notificationService.EnviarNotificacionProblemaRecurrenteAsync(ticketId));
                }
                ticketsRecurrentes.Add(ticket);
            }
        }

        return ticketsRecurrentes.ToDtos();
    });

    private string GenerarHashProblema(string titulo, string descripcion)
    {
        var textoCompleto = $"{titulo.ToLowerInvariant().Trim()} {descripcion.ToLowerInvariant().Trim()}";
        // Order-insensitive: the same keywords in a different order give the same fingerprint.
        var palabrasClave = ExtraerPalabrasClave(textoCompleto)
            .Distinct()
            .OrderBy(p => p, StringComparer.Ordinal);

        using var sha256 = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(string.Join(" ", palabrasClave));
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }

    private List<string> ExtraerPalabrasClave(string texto)
    {
        // Implementación simple - en producción usarías NLP más sofisticado
        var palabrasComunes = new HashSet<string> { "el", "la", "los", "las", "un", "una", "de", "del", "en", "con", "por", "para", "que", "se", "es", "no", "tiene", "hay" };

        return texto.Split(new[] { ' ', '.', ',', ';', ':', '!', '?' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length > 3 && !palabrasComunes.Contains(p))
            .Take(10)
            .ToList();
    }

    public async Task<IEnumerable<TicketDto>> GetByUsuarioAsync(int usuarioId) =>
        (await _ticketRepository.GetByUsuarioCreadorAsync(usuarioId)).ToDtos();

    public async Task<IEnumerable<TicketDto>> GetAsignadosAsync(int usuarioId) =>
        (await _ticketRepository.GetByUsuarioAsignadoAsync(usuarioId)).ToDtos();

    public async Task<IEnumerable<TicketDto>> GetSinAsignarAsync() =>
        (await _ticketRepository.GetSinAsignarAsync()).ToDtos();

    public Task<TicketDto> AsignarAsync(int ticketId, int usuarioAsignadoId, int? usuarioAsignadorId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");
        EnsureAbierto(ticket);

        // A ticket can only go to an existing, active user (otherwise the foreign key would fail later).
        var asignado = await _usuarioRepository.GetByIdAsync(usuarioAsignadoId);
        if (asignado is null || !asignado.EsActivo)
            throw new AsignacionException("El usuario no existe o está inactivo");

        var asignadoAnterior = ticket.UsuarioAsignadoId;
        ticket.UsuarioAsignadoId = usuarioAsignadoId;
        ticket.FechaAsignacion = DateTime.UtcNow;
        CambiarEstado(ticket, EstadoTicket.Asignado);

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioAsignadorId,
            Accion = TipoAccionTicket.Asignacion,
            Descripcion = usuarioAsignadorId is null
                ? $"Ticket asignado automáticamente a {asignado.Nombres} {asignado.Apellidos}".Trim()
                : $"Ticket asignado a {asignado.Nombres} {asignado.Apellidos}".Trim()
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);

        // Re-assigning to the same person changes nobody's workload.
        if (asignadoAnterior != usuarioAsignadoId)
        {
            if (asignadoAnterior is int anterior)
                await _usuarioRepository.ActualizarCargaTrabajoAsync(anterior, -1);
            await _usuarioRepository.ActualizarCargaTrabajoAsync(usuarioAsignadoId, 1);
        }

        await _uow.AfterCommitAsync(() => _notificationService.EnviarNotificacionTicketAsignadoAsync(ticketId, usuarioAsignadoId));

        return ticketActualizado.ToDto();
    });

    public Task<TicketDto> ResolverAsync(int ticketId, string solucion, int usuarioId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");
        EnsureAbierto(ticket);

        ticket.SolucionAplicada = solucion;
        CambiarEstado(ticket, EstadoTicket.Resuelto);
        ticket.FechaResolucion = DateTime.UtcNow;
        RegistrarPrimeraRespuesta(ticket, usuarioId);

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Resolucion,
            Descripcion = "Ticket resuelto",
            ValorNuevo = solucion
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);
        if (ticket.UsuarioAsignadoId is int asignadoId)
            await _usuarioRepository.ActualizarCargaTrabajoAsync(asignadoId, -1);

        var creadorId = ticket.UsuarioCreadorId;
        await _uow.AfterCommitAsync(() => _notificationService.EnviarNotificacionTicketResueltoAsync(ticketId, creadorId));

        return ticketActualizado.ToDto();
    });

    public Task<TicketDto> CerrarAsync(int ticketId, int usuarioId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");
        EnsureNoFinalizado(ticket);

        var estabaAbierto = EstaAbierto(ticket.Estado);
        CambiarEstado(ticket, EstadoTicket.Cerrado);
        RegistrarPrimeraRespuesta(ticket, usuarioId);

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Cierre,
            Descripcion = "Ticket cerrado"
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);
        // A resolved ticket already released its workload in ResolverAsync.
        if (estabaAbierto && ticket.UsuarioAsignadoId is int asignadoId)
            await _usuarioRepository.ActualizarCargaTrabajoAsync(asignadoId, -1);
        return ticketActualizado.ToDto();
    });

    public Task<TicketDto> CambiarEstadoAsync(int ticketId, EstadoTicket nuevoEstado, int usuarioId) => _uow.ExecuteAsync(async () =>
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");
        EnsureNoFinalizado(ticket);

        var estadoAnterior = ticket.Estado;
        CambiarEstado(ticket, nuevoEstado);
        RegistrarPrimeraRespuesta(ticket, usuarioId);

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.CambioEstado,
            Descripcion = $"Estado cambiado de {estadoAnterior} a {nuevoEstado}",
            ValorAnterior = estadoAnterior.ToString(),
            ValorNuevo = nuevoEstado.ToString()
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);

        // Keep the assignee's workload in step with the ticket leaving / re-entering the open states.
        if (ticket.UsuarioAsignadoId is int asignadoId)
        {
            var abiertoAntes = EstaAbierto(estadoAnterior);
            var abiertoAhora = EstaAbierto(nuevoEstado);
            if (abiertoAntes && !abiertoAhora)
                await _usuarioRepository.ActualizarCargaTrabajoAsync(asignadoId, -1);
            else if (!abiertoAntes && abiertoAhora)
                await _usuarioRepository.ActualizarCargaTrabajoAsync(asignadoId, 1);
        }

        return ticketActualizado.ToDto();
    });

    public async Task ProcesarTicketsVencidosAsync()
    {
        // Each ticket is handled on its own, so one failure never blocks the rest, and a ticket is
        // flagged as handled so the next run does not notify (or escalate) it again.
        var vencidos = (await _ticketRepository.GetVencidosSLAAsync()).Select(t => t.Id).ToList();
        foreach (var ticketId in vencidos)
        {
            var escalar = await _uow.ExecuteAsync(async () =>
            {
                var ticket = await _ticketRepository.GetByIdAsync(ticketId);
                // A resolved / closed / cancelled ticket can no longer breach its SLA.
                if (ticket is null || !EstaAbierto(ticket.Estado) || ticket.SlaVencidoNotificado)
                    return false;

                ticket.SlaVencidoNotificado = true;
                await _ticketRepository.UpdateAsync(ticket);
                await _uow.AfterCommitAsync(() => _notificationService.EnviarNotificacionSLAVencidoAsync(ticketId));

                return ticket.Prioridad is PrioridadTicket.Critica or PrioridadTicket.Urgente;
            });

            // Auto-escalar si es crítico. A separate unit of work: if there is nowhere to escalate to,
            // that attempt rolls back without losing the "SLA expired" flag above.
            if (escalar)
            {
                try
                {
                    // No user is behind an automatic escalation.
                    await EscalarAsync(ticketId, null, "Escalamiento automático por SLA vencido");
                }
                catch (AsignacionException)
                {
                    // Ya está en el nivel máximo, o no hay nadie disponible en el siguiente nivel
                }
            }
        }

        // First-response deadline: nobody from support has acted on the ticket in time.
        var sinRespuesta = (await _ticketRepository.GetRespuestaVencidaAsync()).Select(t => t.Id).ToList();
        foreach (var ticketId in sinRespuesta)
        {
            await _uow.ExecuteAsync(async () =>
            {
                var ticket = await _ticketRepository.GetByIdAsync(ticketId);
                if (ticket is null || !EstaAbierto(ticket.Estado)
                    || ticket.FechaPrimeraRespuesta is not null || ticket.RespuestaVencidaNotificada)
                    return;

                ticket.RespuestaVencidaNotificada = true;
                await _ticketRepository.UpdateAsync(ticket);
                await _uow.AfterCommitAsync(() => _notificationService.EnviarNotificacionRespuestaVencidaAsync(ticketId));
            });
        }
    }

    /// <summary>
    /// A deadline <paramref name="duracion"/> after <paramref name="desde"/>: wall-clock, or business hours when the
    /// ticket's SLA works that way.
    /// </summary>
    private DateTime Plazo(DateTime desde, TimeSpan duracion, bool horarioLaboral) =>
        horarioLaboral ? _horario.Sumar(desde, duracion) : desde + duracion;

    /// <summary>
    /// Changes the state and runs the SLA clock with it: while the ticket waits for the requester (PendienteUsuario)
    /// the clock is stopped, and when it leaves that state the deadlines move back by the time it was stopped
    /// (business time for business-hours SLAs).
    /// </summary>
    private void CambiarEstado(Ticket ticket, EstadoTicket nuevo)
    {
        var ahora = DateTime.UtcNow;
        if (nuevo == EstadoTicket.PendienteUsuario)
        {
            ticket.FechaInicioPausaSla ??= ahora;
        }
        else if (ticket.FechaInicioPausaSla is DateTime inicio)
        {
            var pausa = ticket.UsaHorarioLaboral ? _horario.Entre(inicio, ahora) : ahora - inicio;
            if (pausa > TimeSpan.Zero)
            {
                if (ticket.FechaVencimientoSLA is DateTime vence)
                    ticket.FechaVencimientoSLA = Plazo(vence, pausa, ticket.UsaHorarioLaboral);
                if (ticket.FechaVencimientoRespuesta is DateTime responde && ticket.FechaPrimeraRespuesta is null)
                    ticket.FechaVencimientoRespuesta = Plazo(responde, pausa, ticket.UsaHorarioLaboral);
            }
            ticket.FechaInicioPausaSla = null;
        }

        ticket.Estado = nuevo;
    }

    /// <summary>Support's first action on a ticket (by someone other than the requester) stops the response clock.</summary>
    private static void RegistrarPrimeraRespuesta(Ticket ticket, int? usuarioId)
    {
        if (ticket.FechaPrimeraRespuesta is null && usuarioId is int id && id != ticket.UsuarioCreadorId)
            ticket.FechaPrimeraRespuesta = DateTime.UtcNow;
    }

    /// <summary>Open = still being worked on. Resuelto, Cerrado and Cancelado hold no workload.</summary>
    private static bool EstaAbierto(EstadoTicket estado) =>
        estado is not (EstadoTicket.Resuelto or EstadoTicket.Cerrado or EstadoTicket.Cancelado);

    /// <summary>Assign, escalate and resolve only make sense on an open ticket (reopen it first).</summary>
    private static void EnsureAbierto(Ticket ticket)
    {
        if (!EstaAbierto(ticket.Estado))
            throw new TicketValidationException($"El ticket {ticket.Id} está {ticket.Estado} y no admite esta operación");
    }

    /// <summary>Closed and cancelled tickets are final; a resolved one can still be closed or reopened.</summary>
    private static void EnsureNoFinalizado(Ticket ticket)
    {
        if (ticket.Estado is EstadoTicket.Cerrado or EstadoTicket.Cancelado)
            throw new TicketValidationException($"El ticket {ticket.Id} está {ticket.Estado} y no admite cambios");
    }
}
