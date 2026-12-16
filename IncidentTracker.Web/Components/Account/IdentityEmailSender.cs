using System.Net;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web.Components.Account
{
    /// <summary>
    /// Sends the account e-mails of ASP.NET Core Identity (confirm address, reset password) through the e-mail queue.
    /// The links arrive already HTML-encoded from Identity, so they go into the markup as they are.
    /// </summary>
    internal sealed class IdentityEmailSender(ICorreoService correo) : IEmailSender<ApplicationUser>
    {
        public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
            correo.EncolarAsync(email, T("Confirma tu correo — Incident Tracker"),
                Plantilla(T("Confirma tu correo"),
                    T("Gracias por registrarte. Confirma tu cuenta con este enlace: <a href='{0}'>confirmar mi correo</a>.", confirmationLink)));

        public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
            correo.EncolarAsync(email, T("Restablece tu contraseña — Incident Tracker"),
                Plantilla(T("Restablece tu contraseña"),
                    T("Para elegir una contraseña nueva usa este enlace: <a href='{0}'>restablecer mi contraseña</a>. Si no lo pediste tú, ignora este mensaje.", resetLink)));

        public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
            correo.EncolarAsync(email, T("Código para restablecer tu contraseña — Incident Tracker"),
                Plantilla(T("Restablece tu contraseña"),
                    T("Tu código para restablecer la contraseña es: <strong>{0}</strong>. Si no lo pediste tú, ignora este mensaje.", WebUtility.HtmlEncode(resetCode))));

        private static string Plantilla(string titulo, string cuerpo) =>
            $"<h2>{titulo}</h2><p>{cuerpo}</p><hr /><p style=\"color:#666;font-size:12px\">{T("Mensaje automático de Incident Tracker.")}</p>";
    }
}
