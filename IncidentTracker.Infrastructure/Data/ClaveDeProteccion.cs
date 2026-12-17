namespace IncidentTracker.Infrastructure.Data;

/// <summary>A key of ASP.NET's data protection (cookies, anti-forgery tokens), kept in the database so all instances share it.</summary>
public class ClaveDeProteccion
{
    public int Id { get; set; }
    public string NombreAmigable { get; set; } = string.Empty;
    public string Xml { get; set; } = string.Empty;
}
