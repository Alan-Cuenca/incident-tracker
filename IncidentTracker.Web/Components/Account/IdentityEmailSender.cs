using System.Net;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;

namespace IncidentTracker.Web.Components.Account
{
    /// <summary>
    /// Sends the account e-mails of ASP.NET Core Identity (confirm address, reset password) through the e-mail queue.
    /// The links arrive already HTML-encoded from Identity, so they go into the markup as they are.
    /// </summary>
    internal sealed class IdentityEmailSender(ICorreoService correo) : IEmailSender<ApplicationUser>
    {
        public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
            correo.EncolarAsync(email, "Confirma tu correo — Incident Tracker",
                Plantilla("Confirma tu correo",
                    $"Gracias por registrarte. Confirma tu cuenta con este enlace: <a href=\"{confirmationLink}\">confirmar mi correo</a>."));

        public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
            correo.EncolarAsync(email, "Restablece tu contraseña — Incident Tracker",
                Plantilla("Restablece tu contraseña",
                    $"Para elegir una contraseña nueva usa este enlace: <a href=\"{resetLink}\">restablecer mi contraseña</a>. Si no lo pediste tú, ignora este mensaje."));

        public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
            correo.EncolarAsync(email, "Código para restablecer tu contraseña — Incident Tracker",
                Plantilla("Restablece tu contraseña",
                    $"Tu código para restablecer la contraseña es: <strong>{WebUtility.HtmlEncode(resetCode)}</strong>. Si no lo pediste tú, ignora este mensaje."));

        private static string Plantilla(string titulo, string cuerpo) =>
            $"<h2>{titulo}</h2><p>{cuerpo}</p><hr /><p style=\"color:#666;font-size:12px\">Mensaje automático de Incident Tracker.</p>";
    }
}
