using IncidentTracker.Infrastructure.Data;
using Microsoft.Data.SqlClient;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("E2E_CONNECTION_STRING")))
            Skip = "Set E2E_CONNECTION_STRING to a SQL Server (see the README) to run this test.";
    }
}

/// <summary>The lock shared by instances, against a real SQL Server (the same one the browser tests use).</summary>
public sealed class BloqueoEnSqlServerTests : IAsyncLifetime
{
    private readonly string _nombreBd = $"IncidentTrackerLock_{Guid.NewGuid():N}";
    private string _maestra = "";
    private BloqueoEnSqlServer? _bloqueo;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("E2E_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(cs))
            return;

        _maestra = new SqlConnectionStringBuilder(cs) { InitialCatalog = "master" }.ConnectionString;
        await Ejecutar($"CREATE DATABASE [{_nombreBd}]");
        var propia = new SqlConnectionStringBuilder(cs) { InitialCatalog = _nombreBd }.ConnectionString;
        _bloqueo = new BloqueoEnSqlServer(propia);
    }

    public async Task DisposeAsync()
    {
        if (_bloqueo is null)
            return;
        SqlConnection.ClearAllPools();
        await Ejecutar($"ALTER DATABASE [{_nombreBd}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_nombreBd}]");
    }

    private async Task Ejecutar(string sql)
    {
        await using var conn = new SqlConnection(_maestra);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    [SqlServerFact]
    public async Task OnlyOneHolderAtATime_AndItCanBeTakenAgainOnceReleased()
    {
        var primero = await _bloqueo!.AdquirirAsync("prueba", TimeSpan.Zero);
        Assert.NotNull(primero);

        Assert.Null(await _bloqueo.AdquirirAsync("prueba", TimeSpan.Zero)); // taken: the second does not wait
        var otro = await _bloqueo.AdquirirAsync("otra-cosa", TimeSpan.Zero);
        Assert.NotNull(otro); // different names do not get in each other's way

        await primero!.DisposeAsync();
        var tercero = await _bloqueo.AdquirirAsync("prueba", TimeSpan.Zero);
        Assert.NotNull(tercero);

        await tercero!.DisposeAsync();
        await otro!.DisposeAsync();
    }

    [SqlServerFact]
    public async Task ASecondInstanceCanWaitForTheFirstToFinish()
    {
        var primero = await _bloqueo!.AdquirirAsync("migraciones", TimeSpan.Zero);
        Assert.NotNull(primero);

        var esperando = _bloqueo.AdquirirAsync("migraciones", TimeSpan.FromSeconds(20));
        await Task.Delay(1500);
        Assert.False(esperando.IsCompleted); // still waiting

        await primero!.DisposeAsync();
        var segundo = await esperando;
        Assert.NotNull(segundo);
        await segundo!.DisposeAsync();
    }

    [SqlServerFact]
    public async Task ATimeoutAnswersNull_NotAnError()
    {
        await using var primero = await _bloqueo!.AdquirirAsync("lenta", TimeSpan.Zero);

        Assert.Null(await _bloqueo.AdquirirAsync("lenta", TimeSpan.FromMilliseconds(300)));
    }
}
