using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Microsoft.Playwright;

namespace IncidentTracker.E2E.Tests;

/// <summary>
/// Starts the real web app (a <c>dotnet IncidentTracker.Web.dll</c> process on a free port) against a brand-new
/// SQL Server database, seeded with the demo accounts, and a Chrome driven by Playwright. Everything is removed afterwards.
/// </summary>
public sealed class AppFixture : IAsyncLifetime
{
    // Test-only values for a throw-away database.
    public const string Password = "E2e!Demo-2026-Pass";
    public const string AdminEmail = "admin@e2e.incidenttracker.test";
    public const string Dominio = "incidenttracker.test"; // the seed's demo accounts: usuario@…, tecnico1@…, experto@…, spoc@…

    private Process? _app;
    private Process? _segunda;
    private string? _connectionString;
    private string? _dbName;
    private string? _masterConnection;
    private readonly List<string> _log = new();

    /// <summary>Settings for an app of its own, on top of the shared ones. Set before InitializeAsync.</summary>
    public Dictionary<string, string> Settings { get; } = new();

    /// <summary>Start a second copy of the app on the same database, together with the first one. Set before InitializeAsync.</summary>
    public bool ConSegundaInstancia { get; set; }
    /// <summary>Create the (empty) database before the app starts, as the server setup does; otherwise the app creates it.</summary>
    public bool CrearBaseDeDatosVacia { get; set; }
    /// <summary>Connection string of the database of this run.</summary>
    public string ConnectionString => _connectionString ?? "";
    public string BaseUrl { get; private set; } = "";
    public string SegundaUrl { get; private set; } = "";
    public IPlaywright? Playwright { get; private set; }
    public IBrowser? Browser { get; private set; }

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable(E2EFactAttribute.ConnectionStringVariable);
        if (string.IsNullOrWhiteSpace(cs))
            return; // every test is skipped; nothing to start

        var builder = new SqlConnectionStringBuilder(cs);
        _masterConnection = new SqlConnectionStringBuilder(cs) { InitialCatalog = "master" }.ConnectionString;
        _dbName = $"IncidentTrackerE2E_{Guid.NewGuid():N}";
        builder.InitialCatalog = _dbName;

        _connectionString = builder.ConnectionString;
        if (CrearBaseDeDatosVacia)
        {
            await using var conn = new SqlConnection(_masterConnection);
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE [{_dbName}]";
            await cmd.ExecuteNonQueryAsync();
        }

        BaseUrl = $"http://127.0.0.1:{LibrePuerto()}";
        _app = StartApp(_connectionString, BaseUrl);
        if (ConSegundaInstancia)
        {
            SegundaUrl = $"http://127.0.0.1:{LibrePuerto()}";
            _segunda = StartApp(_connectionString, SegundaUrl);
        }
        await WaitUntilReadyAsync(_app, BaseUrl);
        if (_segunda is not null)
            await WaitUntilReadyAsync(_segunda, SegundaUrl);

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            // An installed browser, so no download is needed: "chrome" (default) or "msedge".
            Channel = Environment.GetEnvironmentVariable("E2E_BROWSER_CHANNEL") ?? "chrome",
            Headless = Environment.GetEnvironmentVariable("E2E_HEADED") != "1"
        });
    }

    private Process StartApp(string connectionString, string url)
    {
        var projectDir = Path.Combine(SolutionRoot(), "IncidentTracker.Web");
        var config = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name; // bin/<Configuration>/net8.0/
        var dll = Path.Combine(projectDir, "bin", config, "net8.0", "IncidentTracker.Web.dll");
        if (!File.Exists(dll))
            throw new FileNotFoundException($"The web app is not built at {dll}");

        var psi = new ProcessStartInfo("dotnet", $"\"{dll}\"")
        {
            WorkingDirectory = projectDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        psi.Environment["ASPNETCORE_URLS"] = url;
        psi.Environment["ConnectionStrings__DefaultConnection"] = connectionString;
        psi.Environment["Database__MigrateOnStartup"] = "true";
        psi.Environment["Seed__AdminEmail"] = AdminEmail;
        psi.Environment["Seed__AdminPassword"] = Password;
        psi.Environment["Seed__CreateDemoUsers"] = "true";
        psi.Environment["Seed__DemoPassword"] = Password;
        psi.Environment["Monitoring__IntervalMinutes"] = "600";
        psi.Environment["Email__Host"] = ""; // no mail server
        psi.Environment["Security__AccountRequestsPerMinute"] = "1000"; // every test signs in from the same address
        foreach (var (clave, valor) in Settings)
            psi.Environment[clave] = valor;

        var proceso = Process.Start(psi)!;
        proceso.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (_log) _log.Add($"[{url}] {e.Data}"); };
        proceso.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (_log) _log.Add($"[{url}] {e.Data}"); };
        proceso.BeginOutputReadLine();
        proceso.BeginErrorReadLine();
        return proceso;
    }

    private async Task WaitUntilReadyAsync(Process app, string baseUrl)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var limite = DateTime.UtcNow.AddSeconds(120);
        while (DateTime.UtcNow < limite)
        {
            if (app.HasExited)
                throw new InvalidOperationException("The web app stopped during startup:\n" + Log());
            try
            {
                using var r = await http.GetAsync(baseUrl);
                if (r.IsSuccessStatusCode)
                    return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(500);
        }
        throw new TimeoutException("The web app did not start in time:\n" + Log());
    }

    public string Log()
    {
        lock (_log) return string.Join(Environment.NewLine, _log.TakeLast(60));
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        Playwright?.Dispose();

        foreach (var proceso in new[] { _app, _segunda })
        {
            if (proceso is { HasExited: false })
            {
                proceso.Kill(entireProcessTree: true);
                await proceso.WaitForExitAsync();
            }
            proceso?.Dispose();
        }

        if (_dbName is not null && _masterConnection is not null)
        {
            try
            {
                await using var conn = new SqlConnection(_masterConnection);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    $"IF DB_ID(N'{_dbName}') IS NOT NULL BEGIN ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_dbName}]; END";
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Could not drop the E2E database {_dbName}: {ex.Message}");
            }
        }
    }

    private static int LibrePuerto()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "IncidentTracker.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("IncidentTracker.sln not found above " + AppContext.BaseDirectory);
    }
}

[CollectionDefinition(Name)]
public sealed class AppCollection : ICollectionFixture<AppFixture>
{
    public const string Name = "app";
}
