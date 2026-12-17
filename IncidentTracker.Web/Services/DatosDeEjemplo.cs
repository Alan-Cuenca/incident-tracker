using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Web.Services;

/// <summary>
/// A demo with something to look at: tickets in every state, with comments, escalations, a recurring problem, an
/// overdue one and a spread of dates, made through the real services (so history, deadlines and notices are the real
/// ones). Only for a database with no tickets yet and the demo accounts (<c>Seed:CreateSampleData</c>).
/// </summary>
public sealed class DatosDeEjemplo(
    ApplicationDbContext db,
    ITicketService tickets,
    TicketWorkflow flujo,
    IUsuarioService usuarios,
    IConocimientoService conocimiento,
    ILogger<DatosDeEjemplo> logger)
{
    private readonly Dictionary<int, int> _diasAtras = new();
    private readonly Dictionary<int, (int Respuesta, int Resolucion)> _minutos = new();
    private Dictionary<string, int> _servicios = new();

    private UsuarioDto _usuario = null!, _spoc = null!, _tecnico1 = null!, _experto = null!;

    public async Task<bool> CrearAsync()
    {
        try
        {
            return await CrearInternoAsync();
        }
        catch (Exception ex)
        {
            // A demo nicety must never stop the app from starting.
            logger.LogError(ex, "The sample data could not be created");
            return false;
        }
    }

    private async Task<bool> CrearInternoAsync()
    {
        if (await db.Tickets.AnyAsync())
        {
            logger.LogInformation("Sample data skipped: there are tickets already");
            return false;
        }

        async Task<UsuarioDto?> Cuenta(string local) => await usuarios.GetByEmailAsync($"{local}@{DatabaseInitializer.DemoEmailDomain}");
        var u = await Cuenta("usuario"); var s = await Cuenta("spoc"); var t1 = await Cuenta("tecnico1"); var ex = await Cuenta("experto");
        _servicios = await db.CatalogosServicio.ToDictionaryAsync(c => c.Nombre, c => c.Id);
        if (u is null || s is null || t1 is null || ex is null || _servicios.Count == 0)
        {
            logger.LogWarning("Sample data needs the demo accounts and an administrator (for the service catalog): skipped");
            return false;
        }
        (_usuario, _spoc, _tecnico1, _experto) = (u, s, t1, ex);

        // ---- Open and in progress ----
        var wifi = await NuevoAsync("Sin Wi-Fi en el laboratorio 3", "Desde esta mañana nadie se conecta a la red inalámbrica del laboratorio 3. Somos 25 estudiantes en clase.",
            "Red e Internet", PrioridadTicket.Alta, 0);
        var wifiTecnico = await AsignadoAsync(wifi);
        Olvidar();
        await flujo.CambiarEstadoAsync(wifiTecnico, wifi.Id, EstadoTicket.EnProgreso);
        Olvidar();
        await flujo.ComentarAsync(wifiTecnico, wifi.Id, "Voy hacia el laboratorio para revisar el punto de acceso.");
        Olvidar();
        await flujo.ComentarAsync(wifiTecnico, wifi.Id, "El punto de acceso del lab 3 se reinició dos veces esta semana: revisar el firmware.", esInterno: true);
        Olvidar();
        await flujo.ComentarAsync(_usuario, wifi.Id, "Sigue sin conectar. ¿Hay alguna novedad? Tenemos examen a las 11.");

        var proyector = await NuevoAsync("El proyector del aula 4 no muestra imagen", "Enciende, pero la pantalla queda azul aunque cambiemos de cable HDMI.",
            "Equipos y laboratorios", PrioridadTicket.Alta, 0);
        var proyectorTecnico = await AsignadoAsync(proyector);
        Olvidar();
        await flujo.ComentarAsync(proyectorTecnico, proyector.Id, "Probé con otro cable y otro equipo: el problema es del proyector.");
        Olvidar();
        await flujo.EscalarAsync(proyectorTecnico, proyector.Id, "Parece un fallo de la tarjeta de video del proyector; requiere revisión de segundo nivel.");
        Olvidar();
        await flujo.ComentarAsync(_experto, proyector.Id, "Recibido. Lo reviso mañana en el aula; si es la tarjeta, pido el repuesto al proveedor.");

        var correoCaido = await NuevoAsync("Caída del servidor de correo", "Nadie del departamento recibe ni envía correos desde las 8:00.",
            "Correo institucional", PrioridadTicket.Urgente, 0);
        Olvidar();
        await flujo.ComentarAsync(_spoc, correoCaido.Id, "Incidente mayor: escalo de inmediato al segundo nivel.", esInterno: true);
        Olvidar();
        await flujo.EscalarAsync(_spoc, correoCaido.Id, "Servicio de correo caído para todo el departamento.");

        var vs = await NuevoAsync("Instalar Visual Studio en el equipo del laboratorio", "Necesito Visual Studio 2022 con la carga de trabajo de ASP.NET para la práctica.",
            "Software y licencias", PrioridadTicket.Baja, 5);
        var vsTecnico = await AsignadoAsync(vs);
        Olvidar();
        await flujo.ComentarAsync(vsTecnico, vs.Id, "¿En qué equipo del laboratorio y qué versión de Windows tiene? Con eso preparo la instalación.");
        Olvidar();
        await flujo.CambiarEstadoAsync(vsTecnico, vs.Id, EstadoTicket.PendienteUsuario);

        await NuevoAsync("La impresora de la biblioteca atasca el papel", "Cada vez que imprimimos más de dos hojas se atasca en la bandeja trasera.",
            "Equipos y laboratorios", PrioridadTicket.Media, 0);

        // Left alone for days: the SLA expires and the monitor escalates it by itself.
        await NuevoAsync("Cuenta bloqueada tras cambiar la contraseña", "Cambié la contraseña y ahora la cuenta aparece bloqueada; no puedo entrar al aula virtual.",
            "Cuentas y accesos", PrioridadTicket.Critica, 2);

        // ---- The same problem again and again: flagged as recurring ----
        // The first two were solved (and closed) already; the third one is open.
        foreach (var (dias, resuelto) in new[] { (9, true), (4, true), (0, false) })
        {
            var lento = await NuevoAsync("Wi-Fi lento en el edificio B", "La conexión Wi-Fi está muy lenta en el edificio B durante las clases.",
                "Red e Internet", PrioridadTicket.Media, dias);
            if (!resuelto)
                continue;
            var lentoTecnico = await AsignadoAsync(lento);
            Olvidar();
            await flujo.ResolverAsync(lentoTecnico, lento.Id, "Se reconfiguró el canal del punto de acceso del edificio B.");
            Olvidar();
            await flujo.CerrarAsync(_usuario, lento.Id);
            _minutos[lento.Id] = (35, 4 * 60);
        }

        // ---- Closed ----
        var correo = await NuevoAsync("No puedo entrar a mi correo institucional", "Al iniciar sesión me dice que el buzón no está disponible.",
            "Correo institucional", PrioridadTicket.Media, 6);
        var correoTecnico = await AsignadoAsync(correo);
        Olvidar();
        await flujo.ComentarAsync(correoTecnico, correo.Id, "Estoy revisando el estado de tu buzón.");
        Olvidar();
        await flujo.ResolverAsync(correoTecnico, correo.Id, "Se restableció el buzón y se limpió la sesión guardada en el navegador.");
        Olvidar();
        await flujo.CerrarAsync(_usuario, correo.Id);
        _minutos[correo.Id] = (25, 3 * 60);

        var vpn = await NuevoAsync("La VPN no conecta desde casa", "Aparece un error de certificado al intentar conectarme a la VPN.",
            "Red e Internet", PrioridadTicket.Media, 9);
        var vpnTecnico = await AsignadoAsync(vpn);
        Olvidar();
        await flujo.ResolverAsync(vpnTecnico, vpn.Id, "La fecha del equipo estaba mal configurada; al corregirla el certificado fue válido.");
        Olvidar();
        await flujo.CerrarAsync(_usuario, vpn.Id);
        _minutos[vpn.Id] = (40, 6 * 60);

        var duplicado = await NuevoAsync("Reporte duplicado de la impresora", "Lo registré dos veces por error.",
            "Equipos y laboratorios", PrioridadTicket.Baja, 3);
        Olvidar();
        await flujo.CancelarAsync(_usuario, duplicado.Id);

        // Quick ones, to give the reports something to count.
        var rapidos = new (string Titulo, string Servicio, PrioridadTicket Prioridad, int Dias, int Respuesta, int Horas, string Solucion, bool Cerrar)[]
        {
            ("Restablecer la clave del Wi-Fi para invitados", "Red e Internet", PrioridadTicket.Baja, 11, 90, 3, "Se generó una clave nueva para la red de invitados.", true),
            ("No llega el correo de matrícula", "Correo institucional", PrioridadTicket.Media, 8, 30, 5, "Se liberó el mensaje de la cuarentena y se añadió el remitente a la lista segura.", true),
            ("Licencia de Office caducada", "Software y licencias", PrioridadTicket.Media, 7, 120, 20, "Se reasignó la licencia desde la consola de administración.", true),
            ("Acceso denegado al aula virtual", "Cuentas y accesos", PrioridadTicket.Alta, 5, 15, 2, "Se habilitó el rol de estudiante en la plataforma.", true),
            ("El teclado del laboratorio 2 no responde", "Equipos y laboratorios", PrioridadTicket.Baja, 4, 200, 26, "Se cambió el teclado por uno nuevo.", false),
            ("Permiso a la carpeta compartida de contabilidad", "Cuentas y accesos", PrioridadTicket.Baja, 12, 60, 8, "Se añadió al grupo de contabilidad tras la autorización de su jefe.", true),
        };
        foreach (var r in rapidos)
        {
            var ticket = await NuevoAsync(r.Titulo, "Solicitud registrada desde el portal de autoservicio.", r.Servicio, r.Prioridad, r.Dias);
            var tecnico = await AsignadoAsync(ticket);
            Olvidar();
            await flujo.ResolverAsync(tecnico, ticket.Id, r.Solucion);
            if (r.Cerrar)
            {
                Olvidar();
                await flujo.CerrarAsync(_usuario, ticket.Id);
            }
            _minutos[ticket.Id] = (r.Respuesta, r.Horas * 60);
        }

        // ---- Knowledge base: the article that helps, linked and rated ----
        Olvidar();
        var articulos = (await conocimiento.ListarAsync(_tecnico1)).ToList();
        if (articulos.FirstOrDefault(a => a.Titulo.StartsWith("Sin conexión Wi-Fi")) is { } articuloWifi)
        {
            Olvidar();
            await conocimiento.VincularATicketAsync(_tecnico1, wifi.Id, articuloWifi.Id);
            Olvidar();
            await conocimiento.CalificarAsync(_usuario, articuloWifi.Id, 5);
            Olvidar();
            await conocimiento.CalificarAsync(_tecnico1, articuloWifi.Id, 4);
            Olvidar();
            await conocimiento.CalificarAsync(_spoc, articuloWifi.Id, 5);
        }
        if (articulos.FirstOrDefault(a => a.Titulo.StartsWith("Conectarse a la VPN")) is { } articuloVpn)
        {
            Olvidar();
            await conocimiento.CalificarAsync(_usuario, articuloVpn.Id, 4);
        }

        await MoverEnElTiempoAsync();

        // The overdue one is now past its deadline: the monitor escalates it, and the repeated one gets its flag.
        Olvidar();
        await tickets.ProcesarTicketsVencidosAsync();
        Olvidar();
        await tickets.DetectarRecurrentesAsync();

        logger.LogInformation("Sample data created: {Cantidad} tickets", await db.Tickets.CountAsync());
        return true;
    }

    /// <summary>The services share this one context: forget what it tracks so each call loads its tickets afresh.</summary>
    private void Olvidar() => db.ChangeTracker.Clear();

    private async Task<TicketDto> NuevoAsync(string titulo, string descripcion, string servicio, PrioridadTicket prioridad, int diasAtras)
    {
        Olvidar();
        Olvidar();
        var ticket = await flujo.CrearAsync(_usuario, new CreateTicketDto
        {
            Titulo = titulo,
            Descripcion = descripcion,
            CatalogoServicioId = _servicios[servicio],
            Prioridad = prioridad
        });
        _diasAtras[ticket.Id] = diasAtras;
        return ticket;
    }

    /// <summary>Who the ticket was assigned to on its own (the least-loaded first-level agent).</summary>
    private async Task<UsuarioDto> AsignadoAsync(TicketDto ticket)
    {
        Olvidar();
        Olvidar();
        var actual = await flujo.GetAsync(_spoc, ticket.Id);
        Olvidar();
        return await usuarios.GetByIdAsync(actual!.UsuarioAsignadoId!.Value) ?? throw new InvalidOperationException("The ticket has nobody assigned");
    }

    /// <summary>Everything that happened to a ticket is moved back by its age, so the data spreads over the last two weeks.</summary>
    private async Task MoverEnElTiempoAsync()
    {
        foreach (var (id, dias) in _diasAtras.Where(p => p.Value > 0))
        {
            await db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Tickets SET
                    FechaCreacion = DATEADD(day, -{dias}, FechaCreacion),
                    FechaAsignacion = DATEADD(day, -{dias}, FechaAsignacion),
                    FechaVencimientoSLA = DATEADD(day, -{dias}, FechaVencimientoSLA),
                    FechaVencimientoRespuesta = DATEADD(day, -{dias}, FechaVencimientoRespuesta),
                    FechaPrimeraRespuesta = DATEADD(day, -{dias}, FechaPrimeraRespuesta),
                    FechaResolucion = DATEADD(day, -{dias}, FechaResolucion),
                    FechaInicioPausaSla = DATEADD(day, -{dias}, FechaInicioPausaSla)
                WHERE Id = {id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE HistorialTickets SET FechaAccion = DATEADD(day, -{dias}, FechaAccion) WHERE TicketId = {id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ComentariosTicket SET FechaCreacion = DATEADD(day, -{dias}, FechaCreacion) WHERE TicketId = {id}");
        }

        // Resolved ones took hours, not the seconds this script needed.
        foreach (var (id, (respuesta, resolucion)) in _minutos)
            await db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Tickets SET
                    FechaPrimeraRespuesta = DATEADD(minute, {respuesta}, FechaCreacion),
                    FechaResolucion = DATEADD(minute, {resolucion}, FechaCreacion)
                WHERE Id = {id}");
    }
}
