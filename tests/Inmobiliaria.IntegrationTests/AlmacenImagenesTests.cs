using Azure;
using Azure.Storage.Blobs;
using Inmobiliaria.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Inmobiliaria.IntegrationTests;

public sealed class AlmacenImagenesTests
{
    private static AlmacenImagenes Crear(string raiz, string? conexion = null, string? contenedor = null, string? endpoint = null)
    {
        var entorno = new Mock<IWebHostEnvironment>();
        entorno.SetupGet(e => e.ContentRootPath).Returns(raiz);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Imagenes:Blob:Conexion"] = conexion, ["Imagenes:Blob:Contenedor"] = contenedor ?? "propiedades",
            ["Imagenes:Blob:Endpoint"] = endpoint
        }).Build();
        return new(config, entorno.Object);
    }

    [Fact]
    public async Task Local_ConservaContenidoYNoSobrescribeNiAceptaRutasExternas()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "almacen-" + Guid.NewGuid().ToString("N"));
        try
        {
            var almacen = Crear(raiz); var nombre = Guid.NewGuid().ToString("N") + ".jpg";
            Assert.Null(await almacen.Abrir(nombre));
            await almacen.Guardar(nombre, new MemoryStream([1, 2, 3]));
            using (var archivo = await almacen.Abrir(nombre))
            {
                Assert.NotNull(archivo); using var copia = new MemoryStream();
                await archivo.CopyToAsync(copia); Assert.Equal(new byte[] { 1, 2, 3 }, copia.ToArray());
            }
            await Assert.ThrowsAsync<IOException>(() => almacen.Guardar(nombre, new MemoryStream([4])));
            await Assert.ThrowsAsync<ArgumentException>(() => almacen.Abrir("../foto.jpg"));
            await Assert.ThrowsAsync<ArgumentException>(() => almacen.Guardar("foto.png", new MemoryStream([1])));
            await Assert.ThrowsAsync<ArgumentException>(() => almacen.Eliminar("/archivo.jpg"));
            Assert.Null(await almacen.Abrir(Guid.NewGuid().ToString("N") + ".jpg"));
            await almacen.Eliminar(nombre); await almacen.Eliminar(nombre);
            Assert.Null(await almacen.Abrir(nombre));
        }
        finally { if (Directory.Exists(raiz)) Directory.Delete(raiz, true); }
    }

    [Fact]
    public async Task IdentidadAdministradaValidaElNombreAntesDeAccederAAzure()
    {
        var almacen = Crear(Path.GetTempPath(), endpoint: "https://prueba.blob.core.windows.net");
        await Assert.ThrowsAsync<ArgumentException>(() => almacen.Abrir("../archivo"));
    }

    [AzuriteFact]
    public async Task Blob_AlmacenaJpegPrivadoNoSobrescribeYLeeArchivoLocalAntiguo()
    {
        var conexion = Environment.GetEnvironmentVariable("INMOBILIARIA_BLOB_TEST_CONNECTION")!;
        var contenedor = new BlobContainerClient(conexion, "prueba-almacen-" + Guid.NewGuid().ToString("N"));
        var raiz = Path.Combine(Path.GetTempPath(), "almacen-" + Guid.NewGuid().ToString("N"));
        await contenedor.CreateAsync();
        try
        {
            var almacen = Crear(raiz, conexion, contenedor.Name);
            var nombre = Guid.NewGuid().ToString("N") + ".jpg";
            await almacen.Guardar(nombre, new MemoryStream([1, 2, 3]));
            Assert.False(Directory.Exists(raiz));
            Assert.Equal("image/jpeg", (await contenedor.GetBlobClient(nombre).GetPropertiesAsync()).Value.ContentType);
            using (var archivo = await almacen.Abrir(nombre))
            {
                Assert.NotNull(archivo); using var copia = new MemoryStream();
                await archivo.CopyToAsync(copia); Assert.Equal(new byte[] { 1, 2, 3 }, copia.ToArray());
            }
            var conflicto = await Assert.ThrowsAsync<RequestFailedException>(() => almacen.Guardar(nombre, new MemoryStream([4])));
            Assert.Equal(409, conflicto.Status);
            await almacen.Eliminar(nombre); Assert.Null(await almacen.Abrir(nombre));
            var carpeta = Path.Combine(raiz, "App_Data", "imagenes"); Directory.CreateDirectory(carpeta);
            await File.WriteAllBytesAsync(Path.Combine(carpeta, nombre), [7, 8]);
            using (var antigua = await almacen.Abrir(nombre))
            { Assert.NotNull(antigua); Assert.Equal(7, antigua.ReadByte()); }
            await almacen.Eliminar(nombre); Assert.Null(await almacen.Abrir(nombre));
        }
        finally
        {
            await contenedor.DeleteIfExistsAsync(); if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
        }
    }
}

public sealed class AzuriteFactAttribute : FactAttribute
{
    public AzuriteFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("INMOBILIARIA_BLOB_TEST_CONNECTION")))
            Skip = "Inicia Azurite y configura INMOBILIARIA_BLOB_TEST_CONNECTION para la prueba Blob.";
    }
}
