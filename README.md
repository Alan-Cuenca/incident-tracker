# Incident Tracker

Help-desk incident management built with **Blazor (.NET 8)**, ASP.NET Core Identity and
Entity Framework Core. Users open tickets against a service catalog; each ticket carries SLA deadlines,
moves through support tiers (technician → expert → vendor) and is auto-assigned to the least-loaded agent.

> **Status: feature complete for a first release.** Tickets, comments, SLAs by priority, notifications
> (in-app, live and by e-mail), a knowledge base and an administration area all run against SQL Server, with
> unit, integration and browser tests. See the [roadmap](#roadmap) for what could come next.

Domain names (`Ticket`, `Usuario`, `CatalogoServicio`, …) and the UI are in Spanish; the project started
as a university group exercise at Universidad Técnica de Ambato.

## Features

- **Ticket lifecycle**: create, assign, change status, escalate, resolve, close, cancel and reopen, with a
  full audit history (automatic actions are recorded as "Sistema"). Each operation is one database transaction:
  ticket, history and workload are saved together or not at all, and notifications go out only after the commit.
- **Comments**: a thread on every ticket. Support staff can also write *internal notes* the requester never sees.
- **SLA by priority**: the active SLA of the ticket's priority sets two deadlines, first response and resolution
  (a priority without an SLA falls back to the one of the service). Support's first public action stops the
  response clock. The form shows the deadlines before you submit.
- **Escalation** across support tiers, with automatic re-assignment at the new tier.
- **Load-balanced assignment**: new tickets go to the first-tier agent with the lowest workload
  (ties broken round robin). The workload is kept in step on assign, re-assign, escalate, resolve, close and cancel.
- **Recurring-problem detection**: tickets are fingerprinted by keywords (order-insensitive); three or more
  with the same fingerprint are flagged.
- **Background SLA monitor**: every few minutes it flags tickets past their resolution or first-response deadline
  (once each), escalates critical/urgent ones automatically and flags recurring problems.
- **Notifications**: in the app (bell with a live counter, no reload needed) and, when SMTP is configured, by e-mail.
- **Knowledge base**: articles with search and categories, public or support-only. Support sees suggested articles
  on a ticket (matched on its words), links the one that solved it, and the article counts the use.
- **Administration** (administrators only): users (profile, active/inactive, roles), SLAs and the service catalog.
- **Roles and permissions**: requesters see only their tickets; support agents see all and work the ones
  assigned to them; SPOC/administrators triage and assign. Enforced in the application layer
  (`TicketWorkflow`, `TicketPermissions`), not just hidden in the UI.

## Architecture

```
IncidentTracker.Domain                Entities, enums, repository interfaces, domain exceptions
IncidentTracker.Application           DTOs, services, validators, permissions
IncidentTracker.Infrastructure        EF Core DbContext + migrations, repositories, unit of work, e-mail, seeding
IncidentTracker.Web                   Blazor Web App (interactive server): pages, Identity, background workers
IncidentTracker.Application.Tests     xUnit + NSubstitute tests of the services
IncidentTracker.Infrastructure.Tests  xUnit tests of the repositories and services on a real SQLite database
IncidentTracker.E2E.Tests             Playwright tests that drive the real app in Chrome (opt-in, see below)
```

Dependencies point inwards: `Web → Infrastructure → Application → Domain`. The repositories are
interfaces in `Domain`, implemented in `Infrastructure`.

The pages run on the server (Blazor Server interactivity) and call the application services directly, so
there is no separate API. Each page operation runs in its own DI scope (and its own `DbContext`), see
`ScopedServiceRunner`. Live notifications are an in-memory fan-out to the open circuits (`UserNotificationHub`),
so they reach users connected to the same server instance; several instances would need a shared backplane.

## Getting started

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and, to run the web
app, SQL Server LocalDB (included with Visual Studio on Windows) or another SQL Server instance.

```bash
dotnet build
dotnet test
dotnet run --project IncidentTracker.Web
```

In Development the app creates the database, applies the migrations and seeds it on startup:
roles, SLAs, a service catalog, a few knowledge-base articles, an administrator and one demo account per role
(requester, three support tiers, SPOC). The e-mail addresses and the shared password are in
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

### Browser tests

`IncidentTracker.E2E.Tests` starts the real app on a free port against a throw-away database and drives it with
[Playwright](https://playwright.dev/dotnet/) in an **installed** Chrome (nothing is downloaded). They are skipped
unless `E2E_CONNECTION_STRING` points at a SQL Server (the server, without a database: each run creates and drops its own):

```powershell
$env:E2E_CONNECTION_STRING = 'Server=(localdb)\mssqllocaldb;Trusted_Connection=True;'
dotnet test IncidentTracker.E2E.Tests
```

`E2E_BROWSER_CHANNEL` picks the browser (`chrome` by default, or `msedge`); `E2E_HEADED=1` shows the window.
CI runs them in their own job against a SQL Server container.

### Docker

```bash
cp .env.example .env        # then change the passwords
docker compose up --build   # app on http://localhost:8080, with a SQL Server container
```

The compose file turns on `Database:MigrateOnStartup`, so the schema, reference data and the administrator
from `.env` are created on first start. CI builds the image on every push.

### E-mail

Leave `Email:Host` empty and the app runs without e-mail (the confirmation link of a new account is shown on screen,
which is only meant for development). Set an SMTP server and the app queues and sends, in the background:

- a copy of every notification to the user's mailbox (with a link to the ticket if `Email:AppUrl` is set),
- the address-confirmation and password-reset mails of Identity; new accounts then have to confirm their address.

```bash
dotnet user-secrets set "Email:Host" "smtp.example.com" --project IncidentTracker.Web
dotnet user-secrets set "Email:FromAddress" "soporte@example.com" --project IncidentTracker.Web
dotnet user-secrets set "Email:User" "..." --project IncidentTracker.Web
dotnet user-secrets set "Email:Password" "..." --project IncidentTracker.Web
```

### Configuration

| Key | Default | Meaning |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | LocalDB | SQL Server connection |
| `Database:MigrateOnStartup` | `true` in Development, else `false` | Apply migrations and seed on startup |
| `Seed:AdminEmail` / `Seed:AdminPassword` | empty | Creates an administrator (and the service catalog and sample articles, which need an author) |
| `Seed:CreateDemoUsers` / `Seed:DemoPassword` | `false` | One demo account per role |
| `Identity:RequireConfirmedAccount` | on when SMTP is configured, else off | Require a confirmed e-mail address to sign in |
| `Monitoring:IntervalMinutes` | `5` | How often the SLA monitor runs |
| `Email:Host`, `Port` (587), `Security` (`StartTls`/`Ssl`/`None`), `User`, `Password` | empty | SMTP server; e-mail is off while `Host` or `FromAddress` is empty |
| `Email:FromAddress`, `FromName` | empty, `Incident Tracker` | Sender of every message |
| `Email:AppUrl` | empty | Public address of the app, for links inside e-mails |
| `Email:SendNotifications` | `true` | Also e-mail every notification (Identity mails are always sent) |

## Roadmap

- [x] EF Core mapping, migrations, repositories, DI, seed data, FluentValidation.
- [x] Ticket screens: create, list, detail, assign / escalate / resolve / close.
- [x] In-app notifications, live (no reload) and by e-mail through SMTP.
- [x] SLA by ticket priority, with a first-response deadline.
- [x] Comments and internal notes on tickets.
- [x] Knowledge base screens and ticket ↔ article linking.
- [x] Administration screens: users and roles, SLAs, service catalog.
- [x] A unit of work: one transaction per operation, side effects after the commit.
- [x] Browser-level (end-to-end) tests of the Blazor pages.
- [x] Docker image and compose file, CI for build, tests, image and browser tests.
- [ ] Hosted deployment (a public environment) and a backplane (Redis / Azure SignalR) to run several instances.
- [ ] Attachments on tickets and comments.
- [ ] Per-user notification preferences, and rating articles (the model has `CalificacionPromedio`).
- [ ] Business-hours SLAs (deadlines count wall-clock hours today) and SLA pause while waiting for the user.
- [ ] Reports: tickets per service / agent, SLA compliance, mean time to resolve.

## License

[MIT](LICENSE)
