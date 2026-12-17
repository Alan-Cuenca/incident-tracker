# Incident Tracker

Help-desk incident management built with **Blazor (.NET 8)**, ASP.NET Core Identity and
Entity Framework Core. Users open tickets against a service catalog; each ticket carries SLA deadlines,
moves through support tiers (technician → expert → vendor) and is auto-assigned to the least-loaded agent.

[![CI](https://github.com/Alan-Cuenca/incident-tracker/actions/workflows/ci.yml/badge.svg)](https://github.com/Alan-Cuenca/incident-tracker/actions)

<p align="center">
  <img src="docs/screenshots/tickets.png" alt="The ticket list, with state, priority, assignee and SLA countdown" width="900">
</p>

| | |
| :---: | :---: |
| <img src="docs/screenshots/ticket-detalle.png" alt="A ticket: comments with internal notes, SLA deadlines, actions, suggested knowledge-base articles and history" width="440"><br>**A ticket**: comments, internal notes, SLA clock, history | <img src="docs/screenshots/reportes.png" alt="Reports: SLA compliance, average times, trend of opened and resolved tickets and breakdowns" width="440"><br>**Reports**: SLA compliance, trend, by service, agent, priority |
| <img src="docs/screenshots/landing.png" alt="Landing page" width="440"><br>**Landing page** (Spanish and English) | <img src="docs/screenshots/login.png" alt="Sign-in page" width="440"><br>**Sign-in** |
| <img src="docs/screenshots/conocimiento.png" alt="Knowledge base with search and ratings" width="440"><br>**Knowledge base**: search, categories, ratings | <img src="docs/screenshots/movil-ticket.png" alt="A ticket on a phone" width="200"><br>**Responsive**: the same ticket on a phone |

More: [an escalated ticket](docs/screenshots/ticket-escalado.png), [what a requester sees](docs/screenshots/solicitante-tickets.png)
(only their own tickets), [a technician's queue](docs/screenshots/tickets-tecnico.png) and
[user administration](docs/screenshots/admin-usuarios.png). The screenshots are in Spanish, the default language,
and were taken from the sample data described under [Try it](#try-it-in-two-minutes).

## Try it in two minutes

You need Docker. This starts the app with a SQL Server container and **sample data** (18 tickets in every state,
comments, an escalation, a recurring problem, an overdue ticket, rated articles) and one account per role:

```bash
git clone https://github.com/Alan-Cuenca/incident-tracker.git && cd incident-tracker
cp .env.example .env
# in .env: set SA_PASSWORD, ADMIN_EMAIL, ADMIN_PASSWORD, DEMO_USERS=true, DEMO_PASSWORD and SAMPLE_DATA=true
docker compose up --build   # then open http://localhost:8080
```

Sign in as `admin@incidenttracker.test` (or whatever you set as `ADMIN_EMAIL`) to see everything, as
`usuario@incidenttracker.test` to see only a requester's own tickets, or as `tecnico1`, `experto` or `spoc` for the
support views, all with `DEMO_PASSWORD`. Passwords are never in the repository: you choose them in `.env`.

## What it shows

- **Clean architecture** (Domain → Application → Infrastructure → Web) with the rules in the application layer
  (`TicketWorkflow`, `TicketPermissions`), not hidden in the UI, and one database transaction per operation.
- **A real domain**: SLAs by priority with business hours and pauses, tiered escalation, load-balanced assignment,
  recurring-problem detection and a background monitor.
- **Security**: Identity with lockout, content checks on uploads (whitelist + file signature), an optional ClamAV scan,
  roles enforced server-side, rate limiting, security headers.
- **Operations**: Docker images built by CI, a production compose file with a TLS proxy and backups, file storage in the
  database, a folder or S3, and several instances behind a proxy without Redis.
- **Tests**: about 380 (unit, integration on SQLite and SQL Server, and browser tests with Playwright) running in CI.
- **Bilingual UI** (Spanish and English) with a test that fails when a translation is missing.

> **Status: feature complete for a first release.** Tickets with comments and attachments, SLAs by priority
> (optionally in business hours, with a pause while waiting for the requester), notifications (in-app, live and by
> e-mail, per-user preferences), a rated knowledge base, management reports and an administration area all run
> against SQL Server, with unit, integration and browser tests. See the [roadmap](#roadmap) for what could come next.

Domain names (`Ticket`, `Usuario`, `CatalogoServicio`, …) and the UI are in Spanish; the project started
as a university group exercise at Universidad Técnica de Ambato.

## Features

- **Ticket lifecycle**: create, assign, change status, escalate, resolve, close, cancel and reopen, with a
  full audit history (automatic actions are recorded as "Sistema"). Each operation is one database transaction:
  ticket, history and workload are saved together or not at all, and notifications go out only after the commit.
- **Comments**: a thread on every ticket. Support staff can also write *internal notes* the requester never sees.
- **Attachments**: up to 10 files of 5 MB per ticket (images, PDF, text, Office files, zip), stored in the database.
  The type is checked against a whitelist and the file's own signature, the name is sanitized, and downloads are
  always sent as attachments to people who can see the ticket. A comment can carry up to 5 of them: they show under
  it, and all of them are checked before the comment is saved. The files of an internal note are hidden from the
  requester like the note itself. An optional ClamAV scanner (see *Virus scan*) checks every file before it is stored.
  The bytes live in the database or, if configured, in a folder or an S3 bucket (see *File storage*).
- **SLA by priority**: the active SLA of the ticket's priority sets two deadlines, first response and resolution
  (a priority without an SLA falls back to the one of the service). Support's first public action stops the
  response clock. The form shows the deadlines before you submit.
- **Business hours and pause**: an SLA can count only working hours (Mon-Fri 08:00-17:00 by default, with holidays,
  see `BusinessHours`). While a ticket is *Pendiente del usuario* its SLA clock is stopped; when it resumes, the
  deadlines move back by the time it waited (working time for business-hours SLAs).
- **Escalation** across support tiers, with automatic re-assignment at the new tier.
- **Load-balanced assignment**: new tickets go to the first-tier agent with the lowest workload
  (ties broken round robin). The workload is kept in step on assign, re-assign, escalate, resolve, close and cancel.
- **Recurring-problem detection**: tickets are fingerprinted by keywords (order-insensitive); three or more
  with the same fingerprint are flagged.
- **Background SLA monitor**: every few minutes it flags tickets past their resolution or first-response deadline
  (once each), escalates critical/urgent ones automatically and flags recurring problems.
- **Notifications**: in the app (bell with a live counter, no reload needed) and, when SMTP is configured, by e-mail.
- **Knowledge base**: articles with search and categories, public or support-only, rated 1-5 stars by readers.
  Support sees suggested articles on a ticket (matched on its words), links the one that solved it, and the article
  counts the use.
- **Preferences**: each user chooses whether notifications are also e-mailed and, per kind of notice (assignment, escalation,
  deadline, resolution, comment, recurring problem), whether it shows in the app and whether it is e-mailed. Assignment,
  escalation and deadline notices always show in the app; only their e-mail copy can be dropped.
- **Reports** (SPOC and administrators): tickets of a period by service, agent, priority and state, SLA compliance,
  mean resolution and first-response times, and a trend of tickets opened and resolved (per day, or per week past
  31 days). Downloadable as CSV.
- **Administration** (administrators only): users (profile, active/inactive, roles), SLAs and the service catalog.
- **Roles and permissions**: requesters see only their tickets; support agents see all and work the ones
  assigned to them; SPOC/administrators triage and assign. Enforced in the application layer
  (`TicketWorkflow`, `TicketPermissions`), not just hidden in the UI.

## Languages

The interface is in Spanish (default) and English. The **ES | EN** buttons on the landing page, the login card and
the side menu keep the choice in a cookie. Spanish texts are the keys: write `@T("Texto")` and add its English
version to `IncidentTracker.Web/Resources/Textos.en.resx`; a test fails when one is missing. Messages that the
lower layers write in Spanish are translated when shown (`Textos.Mensajes.cs`). Notification e-mails and the data
loaded by the seed (services, SLAs, sample articles) stay in Spanish.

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
`ScopedServiceRunner`. Live notifications are an in-memory fan-out to the open circuits (`UserNotificationHub`);
each instance also looks in the database every few seconds for the ones another instance created
(`SincronizadorDeAvisos`), so several instances can run side by side (see *Several instances*).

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
docker compose up --build   # app on http://localhost:8080 (change it with WEB_PORT in .env), with a SQL Server container
```

The compose file turns on `Database:MigrateOnStartup`, so the schema, reference data and the administrator
from `.env` are created on first start. CI builds the image on every push.

To try every role locally, set `DEMO_USERS=true` and `DEMO_PASSWORD` in `.env`: the next start adds `spoc`,
`tecnico1`, `tecnico2`, `experto`, `proveedor` and `usuario` `@incidenttracker.test`, all with that password.
Leave it off in a public deployment.

With the demo accounts, `SAMPLE_DATA=true` also creates tickets, comments and ratings to look at, through the real
services (so history, deadlines and notices are the real ones). It only does anything on a database with no tickets.

The port only listens on this machine. `WEB_BIND=0.0.0.0` in `.env` opens it to the network; do that only behind a
reverse proxy with TLS (see [Security](#security)).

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
| `Seed:CreateSampleData` | `false` | With the demo accounts: sample tickets, comments and ratings (only on a database with no tickets) |
| `Identity:RequireConfirmedAccount` | on when SMTP is configured, else off | Require a confirmed e-mail address to sign in |
| `Monitoring:IntervalMinutes` | `5` | How often the SLA monitor runs |
| `BusinessHours:Inicio`, `Fin` | `08:00:00`, `17:00:00` | Working day (local time) for SLAs that count business hours only |
| `BusinessHours:Dias` | Monday to Friday | Working days, e.g. `["Monday", "Tuesday", "Saturday"]` |
| `BusinessHours:UtcOffset` | `-05:00:00` | Local time minus UTC |
| `BusinessHours:Festivos` | empty | Days off, `["2026-12-25", "2027-01-01"]` |
| `Email:Host`, `Port` (587), `Security` (`StartTls`/`Ssl`/`None`), `User`, `Password` | empty | SMTP server; e-mail is off while `Host` or `FromAddress` is empty |
| `Email:FromAddress`, `FromName` | empty, `Incident Tracker` | Sender of every message |
| `Email:AppUrl` | empty | Public address of the app, for links inside e-mails |
| `Email:SendNotifications` | `true` | Also e-mail every notification (Identity mails are always sent) |
| `Identity:AllowRegistration` | `true` | Whether anybody can create their own account |
| `Security:AccountRequestsPerMinute` | `30` | Account form submissions accepted from one address each minute |
| `DataProtection:KeysPath` | empty | Folder for the keys behind cookies; the compose file uses a volume |
| `Realtime:PollSeconds` | `3` | How often each instance looks for notifications created by other instances; `0` turns it off (fine with a single instance) |
| `DataProtection:Store` | empty | `Database` keeps the cookie keys in the database, shared by all instances (otherwise a folder, see `KeysPath`) |
| `Storage:Provider` | `Database` (`Folder` in the server compose file) | Where attachment bytes live: in their row (`Database`), as files in `Storage:Path` (`Folder`) or in a bucket (`S3`) |
| `Storage:S3:Bucket`, `Prefix`, `Region` (`us-east-1`) | empty | The bucket (it must exist), an optional folder inside it, and the AWS region |
| `Storage:S3:Endpoint` | empty (AWS) | Address of an S3-compatible service; the bucket is then addressed by path unless `ForcePathStyle` says otherwise |
| `Storage:S3:AccessKey`, `SecretKey` | empty | Credentials; empty uses the usual AWS sources (environment, profile, instance or task role) |
| `Storage:Path` | empty | Folder for the files (the compose files use the `files` volume, `/files`) |
| `Storage:MoveExistingOnStartup` | `false` (`true` in the compose files) | On startup, move the files still in the database to the folder |
| `Antivirus:Host`, `Port` (3310), `TimeoutSeconds` (30) | empty | ClamAV daemon that scans uploads; empty means no scan. If set and unreachable, uploads are refused |

## Security

- Passwords need 10 characters or more, with upper and lower case, a digit and a symbol.
- Five wrong passwords lock the account for 15 minutes. Account forms are also limited per address.
- Every response carries a content security policy (scripts from this site only), `nosniff`, a ban on being framed
  and a same-origin referrer policy.
- Attachments are checked by extension and content, and are always downloaded, never shown by the browser.
- The container runs as an unprivileged user with no Linux capabilities.

## Deploying to a server

For one server with Docker and a domain name that points at it (ports 80 and 443 open).
`docker-compose.prod.yml` adds on top of the local setup:

- **HTTPS** with Caddy, which gets and renews the certificate. The app is only reachable through it.
- **A database login of its own** for the app, owner of its database only, instead of `sa`.
- **SQL Server Express**, free for production (the default Developer edition is not licensed for it).
- **Daily backups**, verified, kept for 14 days.
- **Self-registration closed**: an administrator creates the accounts in Administration > New user.
- No demo accounts.

In `.env` set strong values for `SA_PASSWORD`, `ADMIN_EMAIL`, `ADMIN_PASSWORD` and `APP_DB_PASSWORD`, set `DOMAIN`,
and the `SMTP_*` values of a mail provider (without them there are no notification e-mails or password recovery). Then:

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
```

### Several instances

To run more than one copy of the app (for capacity, or to replace one without a gap), add the cluster file:

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml -f docker-compose.cluster.yml up -d --build
```

`WEB_REPLICAS` in `.env` sets how many (2 by default); change it and run the same command again. What changes:

- **Sessions stay on one copy.** The pages are live (Blazor keeps each session in the memory of one instance), so the
  proxy (`deploy/Caddyfile.cluster`) pins each visitor to a copy with a cookie, and finds the copies again every few
  seconds. If a copy goes away its users' pages reconnect by reloading.
- **Cookies work on every copy.** The keys behind them (`DataProtection:Store=Database`) live in the database, so there is no
  shared folder to mount. Switching to this signs everybody out once.
- **Live notices cross copies** through the database: each copy looks for new notifications every `Realtime:PollSeconds`
  (3 by default), so a notice made on one copy reaches users connected to another within a few seconds. No Redis or Azure
  SignalR is needed: Blazor's own sessions cannot use a backplane anyway, and this is the only thing the copies had to tell each other.
- **One copy at a time runs the SLA checks** and, when several start together, one migrates and seeds the database while the
  rest wait (an application lock of SQL Server; the database must already exist, which the server setup guarantees).
- **Not shared:** the limit on account forms (`Security:AccountRequestsPerMinute`) counts per copy, and the e-mail queue is
  per copy (a mail waiting in one that crashes is lost, as with a single instance). With the `Folder` storage all copies
  must see the same folder; `Database` and `S3` need nothing.

Tested with two real copies on one database (sign-in on one accepted by the other, one set of keys, a notice made on
one appearing live on the other, both started together on an empty database) and with two containers started together.
Both Caddyfiles pass `caddy validate`, and the cluster one was tried with the real proxy in front of two containers: HTTPS
with a self-signed certificate for `localhost`, visitors spread over both copies, one visitor kept on the same copy for
21 requests, a visitor moved to the other copy when theirs was stopped, and a browser signing in and creating a ticket over
`wss://`. **Not tested:** the real certificate from Let's Encrypt (it needs a public name), and several containers on
more than one machine.

### Virus scan

Off by default. To scan every uploaded file (ticket attachments and files sent with comments), set
`ANTIVIRUS_HOST=clamav` in `.env` and add `--profile antivirus` to the command above: it starts a ClamAV container
(its first start downloads the signatures, which takes a few minutes). The app sends each file to the daemon; an infected
file is refused and nothing is stored. If the scanner cannot be reached the upload is refused too, never stored unchecked.

### File storage

By default an attachment's bytes are kept in its database row. With `Storage:Provider=Folder` (the default in
`docker-compose.prod.yml`; locally set `STORAGE_PROVIDER=Folder` in `.env`) they go to files in a folder instead, and the
row keeps only a key. This keeps the database small and its backups fast.

- Files get a random name under `year/month/`. Nothing but a key made by the app can reach the folder.
- A file is written before its row and removed if saving the row fails; when an attachment is deleted its file goes after the row.
- With the folder on, the files still in the database are moved there on the next start (and again, harmlessly, on each
  later one). **Do not switch back to `Database` afterwards**: the app would not find those files.
- The folder must be backed up together with the database. The backup service of the server setup archives it with each
  database backup (`IncidentTracker_<date>.files.tar.gz` next to the `.bak`).
- The app never deletes tickets, so no file is orphaned by that. A file left behind by a crash between steps is harmless but
  stays on disk.
- A network share works the same way: mount it at `Storage:Path`.

#### S3

`Storage:Provider=S3` keeps the files as objects of a bucket, on AWS or any S3-compatible service (MinIO, Cloudflare R2,
Backblaze B2, Ceph). In `.env`: `STORAGE_PROVIDER=S3`, `S3_BUCKET`, and for a service other than AWS `S3_ENDPOINT`
(plus `S3_ACCESS_KEY` / `S3_SECRET_KEY`; on AWS you can leave them empty and use a role). The same rules as for the
folder apply: random keys, file written before its row, removed after it, existing files moved on startup, do not switch back.

- Create the bucket yourself and keep it **private**: files only leave through the app, which checks who may see each one.
- On startup the app writes and deletes a test object, so a wrong bucket, endpoint or key stops it right there.
- The bucket needs its own backup or versioning; the database backup of the server setup does not include it. Restoring the
  database without the bucket leaves rows whose files are gone (their downloads answer "not found" and the log says why).
- Objects are stored with the generic type `application/octet-stream`; the app decides how each one is served.
- Tested with the official AWS client against a stand-in server (in the unit tests) and against a real S3-compatible
  service, SeaweedFS (once, by hand, with the browser test below). It has not been tried on AWS itself.

To run that browser test against your own service, create the bucket and set `E2E_S3_ENDPOINT`, `E2E_S3_BUCKET`,
`E2E_S3_ACCESS_KEY` and `E2E_S3_SECRET_KEY` next to `E2E_CONNECTION_STRING`; without them it is skipped.

### Backups

They are in the `backups` volume **of the same server**: copy them somewhere else regularly.

```bash
alias prod='docker compose -f docker-compose.yml -f docker-compose.prod.yml'
prod exec backup ls -l /backups
prod cp backup:/backups ./backups-copy
```

To put one back (it replaces the current data):

```bash
prod stop web
prod exec -u 0 backup bash /deploy/restore.sh IncidentTracker_YYYYMMDD_HHMMSS.bak
prod up -d
```

If the backup has a matching `.files.tar.gz` the attachment files are put back too (hence `-u 0`: they belong to the app user).

## Roadmap

- [x] EF Core mapping, migrations, repositories, DI, seed data, FluentValidation.
- [x] Ticket screens: create, list, detail, assign / escalate / resolve / close.
- [x] In-app notifications, live (no reload) and by e-mail through SMTP.
- [x] SLA by ticket priority, with a first-response deadline.
- [x] Comments and internal notes on tickets.
- [x] Knowledge base screens and ticket ↔ article linking.
- [x] Administration screens: users and roles, SLAs, service catalog.
- [x] A unit of work: one transaction per operation, side effects after the commit.
- [x] Attachments on tickets.
- [x] Per-user notification preferences and article ratings.
- [x] Business-hours SLAs and an SLA pause while waiting for the user.
- [x] Reports: tickets per service / agent, SLA compliance, mean time to resolve.
- [x] Browser-level (end-to-end) tests of the Blazor pages.
- [x] Docker image and compose file, CI for build, tests, image and browser tests.
- [x] Several instances side by side: sticky sessions at the proxy, shared cookie keys, notices across instances, one SLA monitor.
- [ ] Hosted deployment (a public environment): needs a server, a domain and an SMTP service.
- [x] Attachments can live in a folder (a volume or a share) instead of the database, with backup and restore.
- [x] S3-compatible object storage for attachments.
- [x] Attachments on comments, and an optional ClamAV virus scan for every upload.
- [x] Export the reports to CSV (opens in Excel; names that would run as formulas are neutralised).
- [x] Chart the trends: tickets opened and resolved per day or week, in the reports and in the CSV.
- [x] Per-category notification preferences: in the app and by e-mail, for each kind of notice.

## License

[MIT](LICENSE)
