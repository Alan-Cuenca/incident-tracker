using AutoMapper;
using FISEI.GestionIncidentesHCI.Application.DTOs;
using FISEI.GestionIncidentesHCI.Application.Interfaces;
using FISEI.GestionIncidentesHCI.Domain.Entities;
using FISEI.GestionIncidentesHCI.Domain.Enums;
using FISEI.GestionIncidentesHCI.Domain.Exceptions;
using FISEI.GestionIncidentesHCI.Domain.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace FISEI.GestionIncidentesHCI.Application.Services;

public class TicketService : ITicketService
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly ICatalogoServicioRepository _catalogoRepository;
    private readonly INotificationService _notificationService;
    private readonly IMapper _mapper;

    public TicketService(
        ITicketRepository ticketRepository,
        IUsuarioRepository usuarioRepository,
        ICatalogoServicioRepository catalogoRepository,
        INotificationService notificationService,
        IMapper mapper)
    {
        _ticketRepository = ticketRepository;
        _usuarioRepository = usuarioRepository;
        _catalogoRepository = catalogoRepository;
        _notificationService = notificationService;
        _mapper = mapper;
    }

    public async Task<TicketDto?> GetByIdAsync(int id)
    {
        var ticket = await _ticketRepository.GetByIdAsync(id);
        return _mapper.Map<TicketDto>(ticket);
    }

    public async Task<IEnumerable<TicketDto>> GetAllAsync()
    {
        var tickets = await _ticketRepository.GetAllAsync();
        return _mapper.Map<IEnumerable<TicketDto>>(tickets);
    }

    public async Task<TicketDto> CreateAsync(CreateTicketDto createTicketDto, int usuarioCreadorId)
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

        // Calcular fecha de vencimiento SLA
        ticket.FechaVencimientoSLA = ticket.FechaCreacion.AddHours(catalogo.SLA.TiempoResolucionHoras);

        var ticketCreado = await _ticketRepository.CreateAsync(ticket);
        
        // Agregar al historial
        ticketCreado.Historial.Add(new HistorialTicket
        {
            TicketId = ticketCreado.Id,
            UsuarioId = usuarioCreadorId,
            Accion = TipoAccionTicket.Creacion,
            Descripcion = "Ticket creado"
        });

        await _ticketRepository.UpdateAsync(ticketCreado);

        return _mapper.Map<TicketDto>(ticketCreado);
    }

    public async Task<TicketDto> AsignarAutomaticoAsync(int ticketId)
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        // Algoritmo de distribución equitativa (Round Robin + Carga menor)
        var usuarioDisponible = await _usuarioRepository.GetSiguienteParaAsignacionAsync(ticket.NivelActual);
        if (usuarioDisponible == null)
            throw new AsignacionException($"No hay usuarios disponibles para nivel {ticket.NivelActual}");

        return await AsignarAsync(ticketId, usuarioDisponible.Id, usuarioDisponible.Id);
    }

    public async Task<TicketDto> EscalarAsync(int ticketId, int usuarioId, string motivo)
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        // Lógica de escalamiento: Técnico -> Experto -> Proveedor
        var siguienteNivel = ticket.NivelActual switch
        {
            NivelSoporte.Tecnico => NivelSoporte.Experto,
            NivelSoporte.Experto => NivelSoporte.Proveedor,
            NivelSoporte.Proveedor => throw new AsignacionException("No se puede escalar más allá del nivel de Proveedor"),
            _ => throw new AsignacionException("Nivel de soporte no válido")
        };

        ticket.NivelActual = siguienteNivel;
        ticket.ContadorEscalamiento++;
        ticket.Estado = EstadoTicket.Escalado;
        ticket.UsuarioAsignadoId = null; // Se reasignará automáticamente

        // Agregar al historial
        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Escalamiento,
            Descripcion = $"Escalado a nivel {siguienteNivel}: {motivo}",
            ValorAnterior = ticket.NivelActual.ToString(),
            ValorNuevo = siguienteNivel.ToString()
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);
        
        // Asignar automáticamente en el nuevo nivel
        var ticketAsignado = await AsignarAutomaticoAsync(ticketId);
        
        await _notificationService.EnviarNotificacionTicketEscaladoAsync(ticketId, ticketAsignado.UsuarioAsignadoId!.Value);

        return ticketAsignado;
    }

    public async Task<IEnumerable<TicketDto>> DetectarRecurrentesAsync()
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
                    await _notificationService.EnviarNotificacionProblemaRecurrenteAsync(ticket.Id);
                }
                ticketsRecurrentes.Add(ticket);
            }
        }

        return _mapper.Map<IEnumerable<TicketDto>>(ticketsRecurrentes);
    }

    private string GenerarHashProblema(string titulo, string descripcion)
    {
        var textoCompleto = $"{titulo.ToLower().Trim()} {descripcion.ToLower().Trim()}";
        var palabrasClave = ExtraerPalabrasClave(textoCompleto);
        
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

    // Implementar los métodos restantes...
    public async Task<IEnumerable<TicketDto>> GetByUsuarioAsync(int usuarioId) =>
        _mapper.Map<IEnumerable<TicketDto>>(await _ticketRepository.GetByUsuarioCreadorAsync(usuarioId));

    public async Task<IEnumerable<TicketDto>> GetAsignadosAsync(int usuarioId) =>
        _mapper.Map<IEnumerable<TicketDto>>(await _ticketRepository.GetByUsuarioAsignadoAsync(usuarioId));

    public async Task<IEnumerable<TicketDto>> GetSinAsignarAsync() =>
        _mapper.Map<IEnumerable<TicketDto>>(await _ticketRepository.GetSinAsignarAsync());

    public async Task<TicketDto> AsignarAsync(int ticketId, int usuarioAsignadoId, int usuarioAsignadorId)
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        ticket.UsuarioAsignadoId = usuarioAsignadoId;
        ticket.FechaAsignacion = DateTime.UtcNow;
        ticket.Estado = EstadoTicket.Asignado;

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioAsignadorId,
            Accion = TipoAccionTicket.Asignacion,
            Descripcion = $"Ticket asignado al usuario {usuarioAsignadoId}"
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);
        await _usuarioRepository.ActualizarCargaTrabajoAsync(usuarioAsignadoId, 1);
        await _notificationService.EnviarNotificacionTicketAsignadoAsync(ticketId, usuarioAsignadoId);

        return _mapper.Map<TicketDto>(ticketActualizado);
    }

    public async Task<TicketDto> ResolverAsync(int ticketId, string solucion, int usuarioId)
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        ticket.SolucionAplicada = solucion;
        ticket.Estado = EstadoTicket.Resuelto;
        ticket.FechaResolucion = DateTime.UtcNow;

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Resolucion,
            Descripcion = "Ticket resuelto",
            ValorNuevo = solucion
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);
        await _usuarioRepository.ActualizarCargaTrabajoAsync(ticket.UsuarioAsignadoId!.Value, -1);
        await _notificationService.EnviarNotificacionTicketResueltoAsync(ticketId, ticket.UsuarioCreadorId);

        return _mapper.Map<TicketDto>(ticketActualizado);
    }

    public async Task<TicketDto> CerrarAsync(int ticketId, int usuarioId)
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        ticket.Estado = EstadoTicket.Cerrado;

        ticket.Historial.Add(new HistorialTicket
        {
            TicketId = ticketId,
            UsuarioId = usuarioId,
            Accion = TipoAccionTicket.Cierre,
            Descripcion = "Ticket cerrado"
        });

        var ticketActualizado = await _ticketRepository.UpdateAsync(ticket);
        return _mapper.Map<TicketDto>(ticketActualizado);
    }

    public async Task<TicketDto> CambiarEstadoAsync(int ticketId, EstadoTicket nuevoEstado, int usuarioId)
    {
        var ticket = await _ticketRepository.GetByIdAsync(ticketId);
        if (ticket == null)
            throw new TicketValidationException("Ticket no encontrado");

        var estadoAnterior = ticket.Estado;
        ticket.Estado = nuevoEstado;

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
        return _mapper.Map<TicketDto>(ticketActualizado);
    }

    public async Task ProcesarTicketsVencidosAsync()
    {
        var ticketsVencidos = await _ticketRepository.GetVencidosSLAAsync();
        foreach (var ticket in ticketsVencidos)
        {
            await _notificationService.EnviarNotificacionSLAVencidoAsync(ticket.Id);
            
            // Auto-escalar si es crítico
            if (ticket.Prioridad == PrioridadTicket.Critica || ticket.Prioridad == PrioridadTicket.Urgente)
            {
                try
                {
                    await EscalarAsync(ticket.Id, 0, "Escalamiento automático por SLA vencido");
                }
                catch (AsignacionException)
                {
                    // Ya está en el nivel máximo
                }
            }
        }
    }
}