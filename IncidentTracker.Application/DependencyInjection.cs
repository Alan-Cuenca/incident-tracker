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
        services.AddScoped<IComentarioService, ComentarioService>();
        services.AddScoped<IAdministracionService, AdministracionService>();
        services.AddScoped<IConocimientoService, ConocimientoService>();
        services.AddScoped<INotificacionService, NotificacionService>();
        services.AddScoped<IAdjuntoService, AdjuntoService>();
        services.AddScoped<IReporteService, ReporteService>();
        services.AddScoped<TicketWorkflow>();

        // The business calendar; the web app replaces it with the configured one.
        services.AddSingleton<IHorarioLaboral>(new HorarioLaboral());

        services.AddSingleton<IValidator<CreateTicketDto>, CreateTicketDtoValidator>();
        services.AddSingleton<IValidator<CreateUsuarioDto>, CreateUsuarioDtoValidator>();
        services.AddSingleton<IValidator<UpdateUsuarioDto>, UpdateUsuarioDtoValidator>();
        services.AddSingleton<IValidator<SaveSlaDto>, SaveSlaDtoValidator>();
        services.AddSingleton<IValidator<SaveArticuloDto>, SaveArticuloDtoValidator>();
        services.AddSingleton<IValidator<SaveServicioDto>, SaveServicioDtoValidator>();

        return services;
    }
}
