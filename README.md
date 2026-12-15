# Incident Tracker

Help-desk incident management built with **Blazor (.NET 8)**, ASP.NET Core Identity and
Entity Framework Core. Users open tickets against a service catalog; each ticket carries an
SLA deadline, moves through support tiers (technician → expert → vendor) and is auto-assigned
to the least-loaded agent.

> **Status: working end to end, still growing.** Registration, login, ticket creation, assignment,
> escalation, resolution and closing all run against SQL Server, with notifications and a background
> SLA monitor. See the [roadmap](#roadmap) for what is still missing.

Domain names (`Ticket`, `Usuario`, `CatalogoServicio`, …) and the UI are in Spanish; the project started
as a university group exercise at Universidad Técnica de Ambato.

## Features

- **Ticket lifecycle**: create, assign, change status, escalate, resolve, close, cancel and reopen, with a
  full audit history (automatic actions are recorded as "Sistema").
- **SLA deadlines** computed from the service catalog entry, shown on every ticket.
- **Escalation** across support tiers, with automatic re-assignment at the new tier.
- **Load-balanced assignment**: new tickets go to the first-tier agent with the lowest workload
  (ties broken round robin). The workload is kept in step on assign, re-assign, escalate, resolve, close and cancel.
- **Recurring-problem detection**: tickets are fingerprinted by keywords (order-insensitive); three or more
  with the same fingerprint are flagged.
- **Background SLA monitor**: every few minutes it escalates critical/urgent tickets whose SLA expired and
  flags recurring problems.
- **In-app notifications** (bell in the menu) when a ticket is assigned, escalated, resolved, past its SLA
  or part of a recurring problem.
- **Roles and permissions**: requesters see only their tickets; support agents see all and work the ones
  assigned to them; SPOC/administrators triage and assign. Enforced in `TicketWorkflow`, not just hidden in the UI.

## Architecture

```
IncidentTracker.Domain                Entities, enums, repository interfaces, domain exceptions
IncidentTracker.Application           DTOs, services (tickets, users, notifications), validators, permissions
IncidentTracker.Infrastructure        EF Core DbContext + migrations, repositories, database seeding
IncidentTracker.Web                   Blazor Web App (interactive server): pages, Identity, background job
IncidentTracker.Application.Tests     xUnit + NSubstitute tests of the services
IncidentTracker.Infrastructure.Tests  xUnit tests of the repositories and the services on a real SQLite database
```

Dependencies point inwards: `Web → Infrastructure → Application → Domain`. The repositories are
interfaces in `Domain`, implemented in `Infrastructure`.

The pages run on the server (Blazor Server interactivity) and call the application services directly, so
there is no separate API. Each page operation runs in its own DI scope (and its own `DbContext`), see
`ScopedServiceRunner`.

## Getting started

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and, to run the web
app, SQL Server LocalDB (included with Visual Studio on Windows) or another SQL Server instance.

```bash
dotnet build
dotnet test
dotnet run --project IncidentTracker.Web
```

In Development the app creates the database, applies the migrations and seeds it on startup:
roles, SLAs, a service catalog, an administrator and one demo account per role (requester, three support
tiers, SPOC). The e-mail addresses and the shared password are in
`IncidentTracker.Web/appsettings.Development.json` (section `Seed`); they are for local use only.

The connection string lives in `IncidentTracker.Web/appsettings.json`. For another server,
override it without touching the file:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your connection string>" --project IncidentTracker.Web
```

Changing the model? Add a migration:

```bash
dotnet tool install --global dotnet-ef        # once
dotnet ef migrations add <Name> --project IncidentTracker.Infrastructure --startup-project IncidentTracker.Web --output-dir Data/Migrations
```

### Docker

```bash
cp .env.example .env        # then change the passwords
docker compose up --build   # app on http://localhost:8080, with a SQL Server container
```

The compose file turns on `Database:MigrateOnStartup`, so the schema, reference data and the administrator
from `.env` are created on first start. (The Dockerfile has not been built on the author's machine yet;
CI builds it on every push.)

### Configuration

| Key | Default | Meaning |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | LocalDB | SQL Server connection |
| `Database:MigrateOnStartup` | `true` in Development, else `false` | Apply migrations and seed on startup |
| `Seed:AdminEmail` / `Seed:AdminPassword` | empty | Creates an administrator (and the service catalog, which needs a responsible user) |
| `Seed:CreateDemoUsers` / `Seed:DemoPassword` | `false` | One demo account per role |
| `Identity:RequireConfirmedAccount` | `false` | Needs a real `IEmailSender`, which is not implemented yet |
| `Monitoring:IntervalMinutes` | `5` | How often the SLA monitor runs |

## Roadmap

- [x] `IncidentTracker.Infrastructure`: EF Core mapping, migrations and repositories.
- [x] Application services registered in DI; `INotificationService` implemented (in-app notifications).
- [x] Ticket screens: create, list, detail, assign / escalate / resolve / close.
- [x] Seed data (SLAs, service catalog, roles).
- [x] FluentValidation rules for the DTOs.
- [x] Deployment files (Dockerfile + compose). Hosted deployment itself is still to do.
- [ ] Real e-mail sender (confirmation, password reset, notifications by mail), then require confirmed accounts.
- [ ] Admin screens: manage users and roles, the service catalog and SLAs (today only through the seed).
- [ ] SLA by ticket priority (the catalog entry fixes the deadline today; `SLA.PrioridadAplicable` and the
      first-response time are not used yet).
- [ ] Knowledge base screens (`ArticuloBDC` exists in the model and repository).
- [ ] Comments on tickets and push (real-time) notifications.
- [ ] A unit of work, so that the several saves of one operation commit or fail together.
- [ ] Browser-level (end-to-end) tests of the Blazor pages.

## License

[MIT](LICENSE)
