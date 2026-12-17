using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Interfaces;

namespace IncidentTracker.Application.Services;

/// <summary>
/// Tells the sessions on this server instance about notifications created by <em>other</em> instances: the signal that
/// reaches the sessions is in memory, so with several instances each one looks in the database for what is new.
/// The ones created here are announced directly too; telling a session twice only refreshes it twice.
/// </summary>
public sealed class SincronizadorDeAvisos
{
    // Ids are given out before the transaction commits, so a slow one can show up after a later one. Looking a bit
    // further back each time, and remembering what was already announced, catches those.
    private const int Solape = 100;

    private int? _ultimoId;
    private readonly HashSet<int> _anunciados = new();

    /// <summary>One look at the database. Returns how many people were told. The first call only marks where "new" starts.</summary>
    public async Task<int> SincronizarAsync(INotificacionRepository notificaciones, IRealtimeNotifier notificador)
    {
        if (_ultimoId is null)
        {
            // What exists now is not news, including the ones that the look-back below would find again.
            _ultimoId = await notificaciones.UltimoIdAsync();
            foreach (var existente in await notificaciones.GetRecientesAsync(Math.Max(0, _ultimoId.Value - Solape)))
                _anunciados.Add(existente.Id);
            return 0;
        }

        var recientes = await notificaciones.GetRecientesAsync(Math.Max(0, _ultimoId.Value - Solape));
        var nuevos = recientes.Where(r => _anunciados.Add(r.Id)).ToList();

        var destinatarios = nuevos.Select(r => r.UsuarioId).Distinct().ToList();
        foreach (var usuarioId in destinatarios)
            await notificador.NuevaNotificacionAsync(usuarioId);

        if (recientes.Count > 0)
            _ultimoId = Math.Max(_ultimoId.Value, recientes.Max(r => r.Id));
        var limite = _ultimoId.Value - Solape;
        _anunciados.RemoveWhere(id => id <= limite);

        return destinatarios.Count;
    }
}
