namespace IncidentTracker.Infrastructure.Seeding;

/// <summary>
/// Optional accounts created on startup. Reference data (roles, SLAs) is always seeded;
/// accounts only when configured, so a production database never gets default credentials.
/// Bound from the "Seed" configuration section.
/// </summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>When both are set, an Administrador account is created (and the service catalog, which needs a responsible user).</summary>
    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }

    /// <summary>Creates one account per role (SPOC, three support tiers, a requester) sharing <see cref="DemoPassword"/>.</summary>
    public bool CreateDemoUsers { get; set; }
    public string? DemoPassword { get; set; }

    /// <summary>
    /// Tickets, comments and ratings to look at, for a demo (read by the web app, which has the services to make them
    /// through; needs the demo accounts and an administrator). Does nothing if there are tickets already.
    /// </summary>
    public bool CreateSampleData { get; set; }
}
