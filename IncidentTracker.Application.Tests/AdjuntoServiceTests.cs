using IncidentTracker.Application.DTOs;
using IncidentTracker.Application.Services;
using IncidentTracker.Domain.Entities;
using IncidentTracker.Domain.Enums;
using IncidentTracker.Domain.Exceptions;
using IncidentTracker.Domain.Interfaces;
using NSubstitute;

namespace IncidentTracker.Application.Tests;

public class AdjuntoServiceTests
{
    private readonly IAdjuntoRepository _adjuntos = Substitute.For<IAdjuntoRepository>();
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly AdjuntoService _sut;

    private static readonly UsuarioDto Solicitante = new() { Id = 10, Nombres = "Ulises", Apellidos = "Solicitante", TiposRol = [TipoRol.Solicitante] };
    private static readonly UsuarioDto Otro = new() { Id = 11, TiposRol = [TipoRol.Solicitante] };
    private static readonly UsuarioDto Tecnico = new() { Id = 7, TiposRol = [TipoRol.SoporteTecnico] };
    private static readonly UsuarioDto Spoc = new() { Id = 3, TiposRol = [TipoRol.SPOC] };

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    public AdjuntoServiceTests()
    {
        _adjuntos.CreateAsync(Arg.Any<AdjuntoTicket>()).Returns(c => { var a = c.Arg<AdjuntoTicket>(); a.Id = 50; return a; });
        _tickets.UpdateAsync(Arg.Any<Ticket>()).Returns(c => c.Arg<Ticket>());
        _sut = new AdjuntoService(_adjuntos, _tickets, new InProcessUnitOfWork());
        HayTicket();
    }

    private Ticket HayTicket(EstadoTicket estado = EstadoTicket.Asignado)
    {
        var ticket = new Ticket { Id = 1, Titulo = "Sin red", UsuarioCreadorId = 10, UsuarioAsignadoId = 7, Estado = estado };
        _tickets.GetByIdAsync(1).Returns(ticket);
        return ticket;
    }

    private static MemoryStream Bytes(byte[] b) => new(b);

    [Fact]
    public async Task Subir_StoresTheFile_WithTheContentTypeOfItsExtension_AndLeavesAHistoryEntry()
    {
        var ticket = HayTicket();

        var dto = await _sut.SubirAsync(Solicitante, 1, "captura.PNG", Bytes(Png));

        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a =>
            a.TicketId == 1 && a.SubidoPorId == 10 && a.NombreArchivo == "captura.PNG" && a.TipoContenido == "image/png" && a.Tamano == Png.Length));
        Assert.Equal("Ulises Solicitante", dto.SubidoPorNombre);
        Assert.Contains(ticket.Historial, h => h.Descripcion == "Adjunto agregado: captura.PNG");
    }

    [Theory]
    [InlineData("virus.exe")]
    [InlineData("script.html")]
    [InlineData("sin-extension")]
    [InlineData("doble.png.exe")]
    public async Task Subir_RejectsExtensionsOutsideTheWhitelist(string nombre)
    {
        await Assert.ThrowsAsync<DomainException>(() => _sut.SubirAsync(Solicitante, 1, nombre, Bytes(Png)));
        await _adjuntos.DidNotReceiveWithAnyArgs().CreateAsync(default!);
    }

    [Fact]
    public async Task Subir_RejectsAFileThatIsNotWhatItsExtensionSays()
    {
        var ex = await Assert.ThrowsAsync<DomainException>(() => _sut.SubirAsync(Solicitante, 1, "foto.png", Bytes("<script>alert(1)</script>"u8.ToArray())));
        Assert.Contains(".png", ex.Message);
    }

    [Fact]
    public async Task Subir_RejectsEmptyAndTooLargeFiles()
    {
        await Assert.ThrowsAsync<DomainException>(() => _sut.SubirAsync(Solicitante, 1, "vacio.txt", Bytes([])));

        var grande = new byte[AdjuntoService.MaxBytes + 1];
        await Assert.ThrowsAsync<DomainException>(() => _sut.SubirAsync(Solicitante, 1, "grande.txt", Bytes(grande)));

        var justo = new byte[AdjuntoService.MaxBytes];
        await _sut.SubirAsync(Solicitante, 1, "justo.txt", Bytes(justo));
    }

    [Fact]
    public async Task Subir_RejectsMoreThanTheLimitPerTicket()
    {
        _adjuntos.ContarPorTicketAsync(1).Returns(AdjuntoService.MaxPorTicket);

        await Assert.ThrowsAsync<DomainException>(() => _sut.SubirAsync(Solicitante, 1, "otro.txt", Bytes([65])));
    }

    [Fact]
    public async Task Subir_StripsPathsAndControlCharactersFromTheName()
    {
        await _sut.SubirAsync(Solicitante, 1, "C:\\Users\\yo\\..\\informe\r\n.txt", Bytes([65]));
        await _sut.SubirAsync(Solicitante, 1, "../../etc/passwd.txt", Bytes([65]));

        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo == "informe.txt"));
        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo == "passwd.txt"));
    }

    [Fact]
    public async Task Subir_ALongNameIsShortenedKeepingItsExtension()
    {
        await _sut.SubirAsync(Solicitante, 1, new string('a', 400) + ".txt", Bytes([65]));

        await _adjuntos.Received(1).CreateAsync(Arg.Is<AdjuntoTicket>(a => a.NombreArchivo.Length == AdjuntoService.MaxNombre && a.NombreArchivo.EndsWith(".txt")));
    }

    [Fact]
    public async Task Subir_IsNotPossible_OnAClosedTicket_OrOneTheUserCannotSee()
    {
        HayTicket(EstadoTicket.Cerrado);
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.SubirAsync(Solicitante, 1, "a.txt", Bytes([65])));

        HayTicket();
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.SubirAsync(Otro, 1, "a.txt", Bytes([65])));
        _tickets.GetByIdAsync(99).Returns((Ticket?)null);
        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.SubirAsync(Solicitante, 99, "a.txt", Bytes([65])));
    }

    [Fact]
    public async Task Listar_IsEmptyForSomeoneWhoCannotSeeTheTicket()
    {
        _adjuntos.GetByTicketAsync(1).Returns(new[] { new AdjuntoTicket { Id = 1, TicketId = 1, NombreArchivo = "a.txt" } });

        Assert.Single(await _sut.ListarAsync(Solicitante, 1));
        Assert.Single(await _sut.ListarAsync(Tecnico, 1));
        Assert.Empty(await _sut.ListarAsync(Otro, 1));
    }

    [Fact]
    public async Task Descargar_OnlyForPeopleWhoSeeTheTicket_AndOnlyIfTheFileBelongsToIt()
    {
        _adjuntos.GetByIdAsync(5).Returns(new AdjuntoTicket { Id = 5, TicketId = 1, NombreArchivo = "a.txt", TipoContenido = "text/plain", Contenido = [65] });
        _adjuntos.GetByIdAsync(6).Returns(new AdjuntoTicket { Id = 6, TicketId = 2, NombreArchivo = "b.txt", Contenido = [66] });

        Assert.NotNull(await _sut.DescargarAsync(Solicitante, 1, 5));
        Assert.Null(await _sut.DescargarAsync(Otro, 1, 5));      // cannot see the ticket
        Assert.Null(await _sut.DescargarAsync(Solicitante, 1, 6)); // file of another ticket
        Assert.Null(await _sut.DescargarAsync(Solicitante, 1, 7)); // unknown
    }

    [Fact]
    public async Task Eliminar_TheUploaderOrASupervisor_NotOthers()
    {
        _adjuntos.GetByIdAsync(5).Returns(new AdjuntoTicket { Id = 5, TicketId = 1, SubidoPorId = 10, NombreArchivo = "a.txt" });

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => _sut.EliminarAsync(Tecnico, 1, 5));
        await _adjuntos.DidNotReceiveWithAnyArgs().DeleteAsync(default);

        await _sut.EliminarAsync(Solicitante, 1, 5);
        await _sut.EliminarAsync(Spoc, 1, 5);
        await _adjuntos.Received(2).DeleteAsync(5);
    }

    [Fact]
    public async Task Eliminar_IsNotPossibleOnAClosedTicket()
    {
        HayTicket(EstadoTicket.Cerrado);
        _adjuntos.GetByIdAsync(5).Returns(new AdjuntoTicket { Id = 5, TicketId = 1, SubidoPorId = 10 });

        await Assert.ThrowsAsync<TicketValidationException>(() => _sut.EliminarAsync(Solicitante, 1, 5));
    }
}
