using IncidentTracker.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class ArticuloRepositoryTests : IDisposable
{
    private readonly TestDb _testDb = new();

    public void Dispose() => _testDb.Dispose();

    private (int AutorId, int TicketId) Datos()
    {
        using var db = _testDb.NewContext();
        var autor = _testDb.AddUsuario(db, "Autor");
        var catalogo = _testDb.AddCatalogo(db, autor);
        var ticket = new Ticket
        {
            Titulo = "Sin red", Descripcion = "desc", UsuarioCreadorId = autor.Id, CatalogoServicioId = catalogo.Id,
            Estado = EstadoTicket.Nuevo, NivelActual = NivelSoporte.Tecnico
        };
        db.Tickets.Add(ticket);
        db.SaveChanges();
        return (autor.Id, ticket.Id);
    }

    private int AddArticulo(int autorId, string titulo, string contenido = "contenido", string claves = "", string categoria = "Red", bool publico = true)
    {
        using var db = _testDb.NewContext();
        var a = new ArticuloBDC { Titulo = titulo, Contenido = contenido, PalabrasClave = claves, Categoria = categoria, AutorId = autorId, EsPublico = publico };
        db.ArticulosBDC.Add(a);
        db.SaveChanges();
        return a.Id;
    }

    [Fact]
    public async Task Buscar_EveryWordMustMatch_InTitleKeywordsOrContent_BestUsedFirst()
    {
        var (autor, _) = Datos();
        var a = AddArticulo(autor, "Reiniciar el switch", "Apagar y encender", "switch red");
        var b = AddArticulo(autor, "Configurar el wifi", "Conectar al switch del piso", "wifi");
        AddArticulo(autor, "Cambiar contraseña", "Desde el portal", "cuenta");
        using (var db = _testDb.NewContext())
        {
            db.ArticulosBDC.Find(b)!.ContadorUsos = 5;
            db.SaveChanges();
        }

        using var lectura = _testDb.NewContext();
        var repo = new ArticuloBDCRepository(lectura);

        Assert.Equal([b, a], (await repo.BuscarAsync("switch")).Select(x => x.Id)); // most used first
        Assert.Equal([b], (await repo.BuscarAsync("switch wifi")).Select(x => x.Id)); // both words
        Assert.Empty(await repo.BuscarAsync("inexistente"));
        Assert.Empty(await repo.BuscarAsync("   "));
    }

    [Fact]
    public async Task LinkingAnArticle_CountsOneUse_OnlyOnce_AndCanBeUndone()
    {
        var (autor, ticketId) = Datos();
        var articulo = AddArticulo(autor, "Reiniciar el switch");

        using (var db = _testDb.NewContext())
        {
            var repo = new ArticuloBDCRepository(db);
            Assert.True(await repo.VincularATicketAsync(articulo, ticketId));
            Assert.False(await repo.VincularATicketAsync(articulo, ticketId)); // already linked
            Assert.False(await repo.VincularATicketAsync(articulo, 9999));     // no such ticket
        }

        using (var db = _testDb.NewContext())
        {
            var repo = new ArticuloBDCRepository(db);
            Assert.Equal([articulo], (await repo.GetByTicketAsync(ticketId)).Select(a => a.Id));
            Assert.Equal(1, db.ArticulosBDC.Find(articulo)!.ContadorUsos);
            Assert.Equal(EstadoTicket.Nuevo, db.Tickets.Find(ticketId)!.Estado); // the ticket itself is untouched

            await repo.DesvincularDeTicketAsync(articulo, ticketId);
        }

        using var verificacion = _testDb.NewContext();
        Assert.Empty(await new ArticuloBDCRepository(verificacion).GetByTicketAsync(ticketId));
        Assert.True(await verificacion.ArticulosBDC.AnyAsync(a => a.Id == articulo)); // the article stays
    }

    [Fact]
    public async Task Categorias_AreDistinctAndSorted()
    {
        var (autor, _) = Datos();
        AddArticulo(autor, "a", categoria: "Red");
        AddArticulo(autor, "b", categoria: "Correo");
        AddArticulo(autor, "c", categoria: "Red");

        using var db = _testDb.NewContext();
        Assert.Equal(["Correo", "Red"], await new ArticuloBDCRepository(db).GetCategoriasAsync());
    }
}
