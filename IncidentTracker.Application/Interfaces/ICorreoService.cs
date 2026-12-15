namespace IncidentTracker.Application.Interfaces;

/// <summary>
/// Outgoing e-mail. <see cref="EncolarAsync"/> only queues the message and returns at once, so a slow or
/// unreachable mail server never delays what the user is doing; a background worker delivers it.
/// </summary>
public interface ICorreoService
{
    /// <summary>E-mail is configured (an SMTP server was set up).</summary>
    bool Habilitado { get; }

    /// <summary>Also send each in-app notification to the user's mailbox.</summary>
    bool EnviarNotificaciones { get; }

    /// <summary>Base address of the web app (e.g. https://soporte.ejemplo.edu), used to build links; may be empty.</summary>
    string UrlBase { get; }

    Task EncolarAsync(string destinatario, string asunto, string cuerpoHtml);
}
