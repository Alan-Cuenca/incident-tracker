using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace IncidentTracker.Infrastructure.Email;

/// <summary>Delivers one message through the configured SMTP server.</summary>
public sealed class SmtpEmailTransport(IOptions<SmtpOptions> options)
{
    private readonly SmtpOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        using var client = new SmtpClient { Timeout = 20_000 };

        var security = _options.Security switch
        {
            SmtpSecurity.Ssl => SecureSocketOptions.SslOnConnect,
            SmtpSecurity.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls
        };

        await client.ConnectAsync(_options.Host, _options.Port, security, ct);
        if (!string.IsNullOrEmpty(_options.User))
            await client.AuthenticateAsync(_options.User, _options.Password, ct);

        await client.SendAsync(new SendRequest(Build(message, _options)), ct);
        await client.DisconnectAsync(true, ct);
    }

    internal static MimeMessage Build(EmailMessage message, SmtpOptions options)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(options.FromName, options.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = SingleLine(message.Subject);

        var cuerpo = new BodyBuilder { HtmlBody = message.HtmlBody };
        mime.Body = cuerpo.ToMessageBody();
        return mime;
    }

    /// <summary>A header must not contain line breaks (ticket titles are typed by users).</summary>
    private static string SingleLine(string text) =>
        text.Replace('\r', ' ').Replace('\n', ' ').Trim();
}
