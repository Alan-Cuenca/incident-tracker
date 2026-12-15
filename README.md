# Incident Tracker

Help-desk incident management built with **Blazor (.NET 8)**, ASP.NET Core Identity and
Entity Framework Core. Users open tickets against a service catalog; each ticket carries an
SLA deadline, moves through support tiers (technician → expert → vendor) and is auto-assigned
to the least-loaded agent.

> **Status: work in progress.** The domain model and the application services are written and
> unit-tested. The persistence layer and the ticket screens are not implemented yet (see the
> [roadmap](#roadmap)). The Blazor shell with ASP.NET Core Identity (registration and login) is scaffolded but has not been run end to end yet; it needs a SQL Server database.

Domain names (`Ticket`, `Usuario`, `CatalogoServicio`, …) are in Spanish; the project started as a
university group exercise at Universidad Técnica de Ambato.

## Features (implemented in the service layer)

- Ticket lifecycle: create, assign, change status, resolve, close, with a full audit history.
- **SLA deadlines** computed from the service catalog entry.
- **Escalation** across support tiers, with automatic re-assignment at the new tier.
- **Load-balanced assignment** (least workload / round robin) behind `IUsuarioRepository`.
- **Recurring-problem detection**: tickets are fingerprinted by keywords; three or more with the
  same fingerprint are flagged.
- Automatic escalation of critical/urgent tickets whose SLA expired.

## Architecture

```
IncidentTracker.Domain          Entities, enums, repository interfaces, domain exceptions
IncidentTracker.Application     DTOs, service interfaces, TicketService, explicit mappings
IncidentTracker.Web             Blazor Web App host: Identity, EF Core (SQL Server)
IncidentTracker.Web.Client      Blazor WebAssembly client: layout, pages
IncidentTracker.Application.Tests   xUnit + NSubstitute tests for TicketService
```

Dependencies point inwards: `Web → Application → Domain`. The repositories are interfaces in
`Domain`; their EF Core implementations are the next piece of work.

## Getting started

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and, to run the web
app, SQL Server LocalDB (included with Visual Studio on Windows) or another SQL Server instance.

```bash
dotnet build
dotnet test
```

To run the web app, apply the Identity migration and start it:

```bash
dotnet tool install --global dotnet-ef        # once
dotnet ef database update --project IncidentTracker.Web
dotnet run --project IncidentTracker.Web
```

The connection string lives in `IncidentTracker.Web/appsettings.json`. For another server,
override it without touching the file:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your connection string>" --project IncidentTracker.Web
```

## Roadmap

- [ ] `IncidentTracker.Infrastructure`: EF Core `DbContext` mapping for the domain entities,
      migrations and repository implementations.
- [ ] Register the application services in DI and implement `INotificationService`.
- [ ] Ticket screens: create, list, detail, assign/escalate/resolve.
- [ ] Seed data (SLAs, service catalog, roles).
- [ ] FluentValidation rules for the DTOs.
- [ ] Deployment (container image + hosted SQL database).

## License

[MIT](LICENSE)
