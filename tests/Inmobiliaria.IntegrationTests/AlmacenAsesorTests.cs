using Azure.Storage.Blobs;
using Inmobiliaria.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Inmobiliaria.IntegrationTests;

public sealed class AlmacenAsesorTests
{
    private static AlmacenImagenes Crear(string raiz, string? conexion = null, string? contenedor = null)
    {
        var entorno = new Mock<IWebHostEnvironment>();
        entorno.SetupGet(e => e.ContentRootPath).Returns(raiz);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Imagenes:Blob:Conexion"] = conexion,
            ["Imagenes:Blob:Contenedor"] = contenedor
        }).Build();
        return new AlmacenImagenes(config, entorno.Object);
    }

    [Fact]
    public async Task Local_AislaFotosDeAsesorYRechazaRutasInvalidas()
    {
        var raiz = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var almacen = Crear(raiz);
            var nombre = Guid.NewGuid().ToString("N") + ".jpg";
            await almacen.GuardarAsesor(nombre, new MemoryStream([1, 2, 3]));
            await almacen.Guardar(nombre, new MemoryStream([4, 5]));
            using (var foto = await almacen.AbrirAsesor(nombre))
            {
                Assert.NotNull(foto);
                Assert.Equal(1, foto.ReadByte());
            }
            await Assert.ThrowsAsync<ArgumentException>(() => almacen.AbrirAsesor("../foto.jpg"));
            await almacen.EliminarAsesor(nombre);
            Assert.Null(await almacen.AbrirAsesor(nombre));
            using var propiedad = await almacen.Abrir(nombre);
            Assert.NotNull(propiedad);
            Assert.Equal(4, propiedad.ReadByte());
        }
        finally { if (Directory.Exists(raiz)) Directory.Delete(raiz, true); }
    }

    // Se ejecuta contra Azurite cuando se proporciona su conexión en el entorno.
    [BlobLocalFact]
    public async Task Blob_GuardaLeeEliminaYConservaLecturaDeFotosAntiguas()
    {
        var conexion = Environment.GetEnvironmentVariable("INMOBILIARIA_BLOB_TEST_CONNECTION")!;
        var container = new BlobContainerClient(conexion, "prueba-asesores-" + Guid.NewGuid().ToString("N"));
        var raiz = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        await container.CreateAsync();
        try
        {
            var almacen = Crear(raiz, conexion, container.Name);
            var nombre = Guid.NewGuid().ToString("N") + ".jpg";
            await almacen.GuardarAsesor(nombre, new MemoryStream([1, 2, 3]));
            Assert.False(Directory.Exists(raiz));
            var blob = container.GetBlobClient("asesores/" + nombre);
            Assert.Equal("image/jpeg", (await blob.GetPropertiesAsync()).Value.ContentType);
            using (var foto = await almacen.AbrirAsesor(nombre))
            {
                Assert.NotNull(foto);
                using var contenido = new MemoryStream();
                await foto.CopyToAsync(contenido);
                Assert.Equal(new byte[] { 1, 2, 3 }, contenido.ToArray());
            }
            Assert.Null(await almacen.Abrir(nombre));
            await almacen.EliminarAsesor(nombre);
            Assert.False((await blob.ExistsAsync()).Value);
            Assert.Null(await almacen.AbrirAsesor(nombre));

            var carpeta = Path.Combine(raiz, "App_Data", "asesores");
            Directory.CreateDirectory(carpeta);
            await File.WriteAllBytesAsync(Path.Combine(carpeta, nombre), [7, 8]);
            using (var antigua = await almacen.AbrirAsesor(nombre))
            {
                Assert.NotNull(antigua);
                Assert.Equal(7, antigua.ReadByte());
            }
            await almacen.EliminarAsesor(nombre);
            Assert.False(File.Exists(Path.Combine(carpeta, nombre)));
        }
        finally
        {
            await container.DeleteIfExistsAsync();
            if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
        }
    }
}

public sealed class BlobLocalFactAttribute : FactAttribute
{
    public BlobLocalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INMOBILIARIA_BLOB_TEST_CONNECTION")))
            Skip = "Requiere la conexión de Azurite en INMOBILIARIA_BLOB_TEST_CONNECTION.";
    }
}
