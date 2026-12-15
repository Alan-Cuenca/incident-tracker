namespace IncidentTracker.Domain.Exceptions;

public class TicketValidationException : DomainException
{
    public TicketValidationException(string message) : base(message) { }
}