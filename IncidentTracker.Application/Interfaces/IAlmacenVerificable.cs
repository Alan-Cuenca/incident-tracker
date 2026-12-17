namespace IncidentTracker.Application.Interfaces;

/// <summary>A file store that can be tried out at startup, so a wrong bucket or key fails then and not at the first upload.</summary>
public interface IAlmacenVerificable
{
    /// <summary>Writes and removes a small test object; throws if the store cannot be used.</summary>
    Task VerificarAsync(CancellationToken cancellationToken = default);
}
