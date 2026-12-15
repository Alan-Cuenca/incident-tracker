using System.Net.Mail;
using System.Threading.Channels;
using IncidentTracker.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Email;

/// <summary>
/// In-memory queue between the code that wants to send a mail and the worker that delivers it.
/// Messages waiting when the app stops are lost (acceptable for notifications; Identity links can be requested again).
/// </summary>
public sealed class EmailQueue : ICorreoService
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly SmtpOptions _options;
    private readonly ILogger<EmailQueue> _logger;

    public EmailQueue(IOptions<SmtpOptions> options, ILogger<EmailQueue> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public bool Habilitado => _options.Habilitado;
    public bool EnviarNotificaciones => _options.Habilitado && _options.SendNotifications;
    public string UrlBase => _options.AppUrl.TrimEnd('/');

    public Task EncolarAsync(string destinatario, string asunto, string cuerpoHtml)
    {
        if (!Habilitado)
        {
            _logger.LogDebug("E-mail is not configured: message \"{Subject}\" was not sent", asunto);
            return Task.CompletedTask;
        }

        // A malformed address would only fail later in the worker; reject it here, where the caller can see it.
        if (!MailAddress.TryCreate(destinatario, out _))
        {
            _logger.LogWarning("Invalid recipient address, message \"{Subject}\" dropped", asunto);
            return Task.CompletedTask;
        }

        if (!_channel.Writer.TryWrite(new EmailMessage(destinatario, asunto, cuerpoHtml)))
            _logger.LogWarning("The e-mail queue is closed, message \"{Subject}\" dropped", asunto);

        return Task.CompletedTask;
    }
}
