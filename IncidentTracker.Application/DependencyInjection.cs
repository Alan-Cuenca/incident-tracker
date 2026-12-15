using FluentValidation;
using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Interfaces;
using IncidentTracker.Application.Services;
using IncidentTracker.Application.Validators;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentTracker.Application;

public static class DependencyInjection
{
    /// <summary>Registers the application services and DTO validators (scoped, like their repositories).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<IUsuarioService, UsuarioService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ICatalogoService, CatalogoService>();
        services.AddScoped<INotificacionService, NotificacionService>();
        services.AddScoped<TicketWorkflow>();

        services.AddSingleton<IValidator<CreateTicketDto>, CreateTicketDtoValidator>();
        services.AddSingleton<IValidator<CreateUsuarioDto>, CreateUsuarioDtoValidator>();
        services.AddSingleton<IValidator<UpdateUsuarioDto>, UpdateUsuarioDtoValidator>();

        return services;
    }
}
