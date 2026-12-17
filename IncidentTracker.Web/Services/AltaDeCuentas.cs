using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;

namespace IncidentTracker.Web.Services;

/// <summary>
/// An administrator creates an account for somebody else: the login and its domain user (a requester; roles are
/// given afterwards). It is how people get in when self-registration is closed.
/// </summary>
public sealed class AltaDeCuentas(IServiceScopeFactory scopeFactory, ILogger<AltaDeCuentas> logger)
{
    /// <returns>The new domain user.</returns>
    public async Task<UsuarioDto> CrearAsync(UsuarioDto actor, string nombres, string apellidos, string correo, string contrasena)
    {
        if (!actor.TiposRol.Contains(TipoRol.Administrador))
            throw new AccesoDenegadoException();

        nombres = nombres.Trim();
        apellidos = apellidos.Trim();
        correo = correo.Trim();
        if (nombres.Length == 0 || apellidos.Length == 0 || correo.Length == 0 || contrasena.Length == 0)
            throw new DomainException(Textos.T("Completa nombres, apellidos, correo y contraseña."));

        await using var scope = scopeFactory.CreateAsyncScope();
        var cuentas = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var usuarios = scope.ServiceProvider.GetRequiredService<IUsuarioService>();

        // The administrator vouches for the address, so there is nothing to confirm.
        var cuenta = new ApplicationUser { UserName = correo, Email = correo, EmailConfirmed = true };
        var resultado = await cuentas.CreateAsync(cuenta, contrasena);
        if (!resultado.Succeeded)
            throw new DomainException(string.Join(" ", resultado.Errors.Select(e => e.Description).Distinct()));

        try
        {
            var usuario = await usuarios.CreateAsync(new CreateUsuarioDto
            {
                IdentityUserId = cuenta.Id,
                Nombres = nombres,
                Apellidos = apellidos,
                Email = correo
            });
            logger.LogInformation("Account {AccountId} created by administrator {AdminId}", cuenta.Id, actor.Id);
            return usuario;
        }
        catch
        {
            // A login without its user would be a half-made account.
            await cuentas.DeleteAsync(cuenta);
            throw;
        }
    }
}
