namespace IncidentTracker.E2E.Tests;

/// <summary>
/// A browser test. It only runs when <c>E2E_CONNECTION_STRING</c> points at a SQL Server where it may create
/// (and drop) a throw-away database; without it the test is skipped, so a plain <c>dotnet test</c> stays fast and
/// needs no browser. See the README for the local and CI setup.
/// </summary>
public sealed class E2EFactAttribute : FactAttribute
{
    public const string ConnectionStringVariable = "E2E_CONNECTION_STRING";

    public E2EFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionStringVariable)))
            Skip = $"Set {ConnectionStringVariable} to run the browser tests (see README).";
    }
}
