using IncidentTracker.Application.Interfaces;
using Microsoft.Data.SqlClient;

namespace IncidentTracker.Infrastructure.Data;

/// <summary>
/// An application lock of SQL Server (sp_getapplock), held on a connection of its own for as long as the lock is kept.
/// It cannot outlive the instance: when the connection closes, the server releases it.
/// </summary>
public sealed class BloqueoEnSqlServer(string cadenaDeConexion) : IBloqueoDistribuido
{
    public async Task<IAsyncDisposable?> AdquirirAsync(string nombre, TimeSpan espera, CancellationToken cancellationToken = default)
    {
        var conexion = new SqlConnection(cadenaDeConexion);
        try
        {
            await conexion.OpenAsync(cancellationToken);
            await using var orden = conexion.CreateCommand();
            orden.CommandText = "DECLARE @r int; EXEC @r = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = @espera; SELECT @r;";
            orden.Parameters.AddWithValue("@recurso", "IncidentTracker:" + nombre);
            orden.Parameters.AddWithValue("@espera", (int)Math.Min(int.MaxValue, espera.TotalMilliseconds));
            orden.CommandTimeout = (int)espera.TotalSeconds + 15;

            // 0 and 1: granted (at once, or after waiting). Negative: timed out, deadlock or error.
            if ((int)(await orden.ExecuteScalarAsync(cancellationToken))! >= 0)
                return new Candado(conexion, nombre);
        }
        catch
        {
            await conexion.DisposeAsync();
            throw;
        }

        await conexion.DisposeAsync();
        return null;
    }

    private sealed class Candado(SqlConnection conexion, string nombre) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var orden = conexion.CreateCommand();
                orden.CommandText = "EXEC sp_releaseapplock @Resource = @recurso, @LockOwner = 'Session';";
                orden.Parameters.AddWithValue("@recurso", "IncidentTracker:" + nombre);
                await orden.ExecuteNonQueryAsync();
            }
            catch (SqlException)
            {
                // Closing the connection releases it anyway.
            }
            finally
            {
                // Out of the pool, so that no connection that still holds a lock is ever reused.
                SqlConnection.ClearPool(conexion);
                await conexion.DisposeAsync();
            }
        }
    }
}
