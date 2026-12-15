namespace IncidentTracker.Infrastructure.Email;

/// <summary>Section <c>Email</c> of the configuration. E-mail stays off until <see cref="Host"/> and <see cref="FromAddress"/> are set.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    /// <summary>StartTls (port 587, the default), Ssl (implicit TLS, port 465) or None (plain, e.g. a local test server).</summary>
    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Incident Tracker";
    /// <summary>Base address of the app, so e-mails can link to a ticket.</summary>
    public string AppUrl { get; set; } = string.Empty;
    /// <summary>Send every in-app notification by e-mail too.</summary>
    public bool SendNotifications { get; set; } = true;

    public bool Habilitado => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}

public enum SmtpSecurity
{
    None,
    StartTls,
    Ssl
}
