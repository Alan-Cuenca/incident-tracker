using System.Xml.Linq;
using IncidentTracker.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Web.Services;

/// <summary>
/// Keeps the data protection keys in the database, so that a cookie or form token made by one instance is valid on
/// another one, with no shared folder. They are stored as the framework gives them (not encrypted), like in a folder:
/// whoever can read the database can read them, and the cookies they protect hold nothing but the session.
/// </summary>
public sealed class RepositorioDeClavesEnBaseDeDatos(IServiceScopeFactory scopeFactory) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.ClavesProteccion.AsNoTracking().OrderBy(c => c.Id).Select(c => c.Xml).ToList()
            .Select(xml => XElement.Parse(xml)).ToList();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.ClavesProteccion.Add(new ClaveDeProteccion { NombreAmigable = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        db.SaveChanges();
    }
}
