using IncidentTracker.Application.Services;
using IncidentTracker.Infrastructure.Almacenamiento;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IncidentTracker.Infrastructure.Tests;

public sealed class AlmacenEnCarpetaTests : IDisposable
{
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("it-almacen-");

    public void Dispose() => _carpeta.Delete(recursive: true);

    private AlmacenEnCarpeta Almacen(string? ruta = null) =>
        new(Options.Create(new AlmacenOptions { Provider = "Folder", Path = ruta ?? _carpeta.FullName }), NullLogger<AlmacenEnCarpeta>.Instance);

    [Fact]
    public async Task AFileIsWrittenUnderItsKey_ReadBack_AndDeleted()
    {
        var almacen = Almacen();
        var clave = AdjuntosEnAlmacen.NuevaClave();

        await almacen.GuardarAsync(clave, [1, 2, 3]);

        Assert.Equal([1, 2, 3], await almacen.LeerAsync(clave));
        Assert.True(File.Exists(Path.Combine(_carpeta.FullName, clave)));
        Assert.Empty(_carpeta.GetFiles("*.tmp", SearchOption.AllDirectories)); // nothing half written is left

        await almacen.BorrarAsync(clave);
        Assert.Null(await almacen.LeerAsync(clave));
        await almacen.BorrarAsync(clave); // already gone: no error
    }

    [Fact]
    public async Task AKeyIsNeverReused()
    {
        var almacen = Almacen();
        var clave = AdjuntosEnAlmacen.NuevaClave();
        await almacen.GuardarAsync(clave, [1]);

        await Assert.ThrowsAsync<IOException>(() => almacen.GuardarAsync(clave, [2]));

        Assert.Equal([1], await almacen.LeerAsync(clave));
        Assert.Empty(_carpeta.GetFiles("*.tmp", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("../secreto")]
    [InlineData("2026/12/../../../secreto")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("2026/12/nombre-que-no-es-nuestro")]
    [InlineData("")]
    public async Task OnlyKeysMadeByTheApplicationAreAccepted(string clave)
    {
        var almacen = Almacen();

        await Assert.ThrowsAsync<ArgumentException>(() => almacen.GuardarAsync(clave, [1]));
        await Assert.ThrowsAsync<ArgumentException>(() => almacen.LeerAsync(clave));
        await Assert.ThrowsAsync<ArgumentException>(() => almacen.BorrarAsync(clave));
    }

    [Fact]
    public void ItNeedsAFolder_AndCreatesIt()
    {
        Assert.Throws<InvalidOperationException>(() => Almacen(""));

        var nueva = Path.Combine(_carpeta.FullName, "no", "existe", "todavia");
        Almacen(nueva);
        Assert.True(Directory.Exists(nueva));
    }
}
