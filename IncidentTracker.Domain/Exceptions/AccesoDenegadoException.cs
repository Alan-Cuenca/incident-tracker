namespace IncidentTracker.Domain.Exceptions;

/// <summary>The signed-in user is not allowed to perform the requested operation.</summary>
public class AccesoDenegadoException : DomainException
{
    public AccesoDenegadoException(string message = "No tienes permiso para realizar esta operación") : base(message) { }
}
