using IncidentTracker.Application.Interfaces;
using IncidentTracker.Domain.Interfaces;
using IncidentTracker.Infrastructure.Email;
using IncidentTracker.Infrastructure.Data;
using IncidentTracker.Infrastructure.Repositories;
using IncidentTracker.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentTracker.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the EF Core context (SQL Server, connection string "DefaultConnection"),
    /// the repositories and the database initializer. Identity itself is configured by the web host.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<ICatalogoServicioRepository, CatalogoServicioRepository>();
        services.AddScoped<IRolRepository, RolRepository>();
        services.AddScoped<IArticuloBDCRepository, ArticuloBDCRepository>();
        services.AddScoped<INotificacionRepository, NotificacionRepository>();
        services.AddScoped<ISlaRepository, SlaRepository>();
        services.AddScoped<IComentarioRepository, ComentarioRepository>();
        services.AddScoped<IAdjuntoRepository, AdjuntoRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        // E-mail: the queue is what the application uses; the web app runs the worker that drains it.
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<ICorreoService>(sp => sp.GetRequiredService<EmailQueue>());
        services.AddSingleton<SmtpEmailTransport>();

        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.AddScoped<DatabaseInitializer>();

        return services;
    }
}
