using IncidentTracker.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web.Components.Account
{
    internal sealed class IdentityUserAccessor(UserManager<ApplicationUser> userManager, IdentityRedirectManager redirectManager)
    {
        public async Task<ApplicationUser> GetRequiredUserAsync(HttpContext context)
        {
            var user = await userManager.GetUserAsync(context.User);

            if (user is null)
            {
                redirectManager.RedirectToWithStatus("Account/InvalidUser", T("Error: no se pudo cargar el usuario con ID «{0}».", userManager.GetUserId(context.User)), context);
            }

            return user;
        }
    }
}
