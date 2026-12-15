using System.Security.Claims;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using Microsoft.AspNetCore.Components.Authorization;

namespace IncidentTracker.Web.Services;

/// <summary>The domain user (<see cref="UsuarioDto"/>) behind the signed-in login account.</summary>
public sealed class CurrentUserService(
    AuthenticationStateProvider authenticationStateProvider,
    ScopedServiceRunner runner,
    ILogger<CurrentUserService> logger)
{
    /// <summary>Null when nobody is signed in.</summary>
    public async Task<UsuarioDto?> GetAsync()
    {
        var principal = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;
        if (principal.Identity?.IsAuthenticated != true)
            return null;

        var identityId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (identityId is null)
            return null;

        var usuario = await runner.RunAsync<IUsuarioService, UsuarioDto?>(s => s.GetByIdentityUserIdAsync(identityId));
        if (usuario is not null)
            // A deactivated user keeps a login but has no access to anything.
            return usuario.EsActivo ? usuario : null;

        // An account without a domain user (created outside the Register page, or its creation failed): make one.
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity.Name ?? identityId;
        var local = email.Split('@')[0];
        logger.LogWarning("Account {IdentityId} had no domain user; creating one", identityId);

        return await runner.RunAsync<IUsuarioService, UsuarioDto?>(async s =>
        {
            await s.CreateAsync(new CreateUsuarioDto
            {
                IdentityUserId = identityId,
                Nombres = local,
                Apellidos = "(sin apellidos)",
                Email = email
            });
            return await s.GetByIdentityUserIdAsync(identityId);
        });
    }
}
