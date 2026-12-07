using System.Net;
using System.Net.Http.Json;
using Inmobiliaria.Api;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SkiaSharp;
using Escenario = Inmobiliaria.IntegrationTests.DetallePublicacionHttpTests.Escenario;

namespace Inmobiliaria.IntegrationTests;

[Collection("Configuracion JWT")]
public sealed class ImagenesGestionHttpTests
{
    private sealed class Fotos : IDisposable
    {
        public Escenario Datos { get; } = new();
        public Mock<IImagenesRepository> Repo { get; } = new();
        public List<ImagenDto> Items { get; } = [];
        public bool Aceptar { get; set; } = true;
        public string Carpeta { get; } = Path.Combine(Path.GetTempPath(), "imagenes-http-" + Guid.NewGuid().ToString("N"));
        public WebApplicationFactory<Program> App { get; }
        public Fotos()
        {
            Repo.Setup(r => r.EsPropietario(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync((int id, int vendedor) => id == 1 && vendedor == 1);
            Repo.Setup(r => r.Listar(It.IsAny<int>())).ReturnsAsync(() => Items.ToList());
            Repo.Setup(r => r.PropiedadPublica(It.IsAny<int>())).ReturnsAsync((int id) => id == 15 ? 1 : (int?)null);
            Repo.Setup(r => r.Agregar(1, 1, It.IsAny<IReadOnlyList<string>>())).ReturnsAsync((int _, int _, IReadOnlyList<string> nombres) =>
            {
                if (!Aceptar) return false;
                foreach (var nombre in nombres) Items.Add(new(Items.Count + 1, nombre, Items.Count));
                return true;
            });
            Repo.Setup(r => r.Eliminar(1, 1, It.IsAny<int>())).ReturnsAsync((int _, int _, int id) =>
            {
                var item = Items.Find(i => i.IdImagen == id);
                if (item is not null) Items.Remove(item);
                return item?.Url;
            });
            App = Datos.App.WithWebHostBuilder(b =>
            {
                b.UseSetting("Imagenes:Carpeta", Carpeta);
                b.UseSetting("Imagenes:Blob:Conexion", "");
                b.UseSetting("Imagenes:Blob:Endpoint", "");
                b.ConfigureServices(s => s.AddSingleton(Repo.Object));
            });
        }
        public HttpClient Cliente(int? usuario = null)
        {
            var c = App.CreateClient();
            if (usuario is int id)
            {
                using var original = Datos.Cliente(id);
                c.DefaultRequestHeaders.Authorization = original.DefaultRequestHeaders.Authorization;
            }
            return c;
        }
        public void Dispose()
        {
            App.Dispose(); Datos.Dispose();
            if (Directory.Exists(Carpeta)) Directory.Delete(Carpeta, true);
        }
    }

    private static byte[] Imagen(SKEncodedImageFormat formato = SKEncodedImageFormat.Png, int ancho = 3, int alto = 2)
    {
        using var bitmap = new SKBitmap(ancho, alto); bitmap.Erase(SKColors.Green);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(formato, 85);
        return data.ToArray();
    }
    private static MultipartFormDataContent Form(params byte[][] imagenes)
    {
        var form = new MultipartFormDataContent();
        foreach (var bytes in imagenes) form.Add(new ByteArrayContent(bytes), "archivos", "foto.dat");
        return form;
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task CargaYDescargaSoloParaDuenioYPublicacionVisible(SKEncodedImageFormat formato)
    {
        using var f = new Fotos(); using var vendedor = f.Cliente(1); using var visitante = f.Cliente();
        using var form = Form(Imagen(formato));
        using var subir = await vendedor.PostAsync("/api/v1/propiedades/1/imagenes", form);
        Assert.Equal(HttpStatusCode.OK, subir.StatusCode);
        var lista = await subir.Content.ReadFromJsonAsync<List<ImagenDto>>();
        var foto = Assert.Single(lista!);
        using var privada = await vendedor.GetAsync($"/api/v1/propiedades/1/imagenes/{foto.IdImagen}/archivo");
        Assert.Equal(HttpStatusCode.OK, privada.StatusCode);
        Assert.Equal("no-store", privada.Headers.CacheControl!.ToString());
        Assert.Equal("image/jpeg", privada.Content.Headers.ContentType!.MediaType);
        using var data = SKBitmap.Decode(await privada.Content.ReadAsByteArrayAsync());
        Assert.Equal(3, data.Width); Assert.Equal(2, data.Height);
        var publicas = await visitante.GetFromJsonAsync<List<ImagenDto>>("/api/v1/publicaciones/15/imagenes");
        Assert.Contains("publicaciones/15/imagenes/", Assert.Single(publicas!).Url);
        using var publica = await visitante.GetAsync("/api/v1/publicaciones/15/imagenes/1/archivo");
        Assert.Equal(HttpStatusCode.OK, publica.StatusCode);
        using var eliminar = await vendedor.DeleteAsync("/api/v1/propiedades/1/imagenes/1");
        Assert.Equal(HttpStatusCode.NoContent, eliminar.StatusCode);
        Assert.Empty(Directory.GetFiles(f.Carpeta));
        using var eliminada = await visitante.GetAsync("/api/v1/publicaciones/15/imagenes/1/archivo");
        Assert.Equal(HttpStatusCode.NotFound, eliminada.StatusCode);
    }

    [Theory]
    [InlineData(1, 3, 2)][InlineData(2, 3, 2)][InlineData(3, 3, 2)][InlineData(4, 3, 2)]
    [InlineData(5, 2, 3)][InlineData(6, 2, 3)][InlineData(7, 2, 3)][InlineData(8, 2, 3)]
    public async Task OrientacionExifSeNormalizaYNoSeConservanMetadatos(int orientacion, int ancho, int alto)
    {
        using var f = new Fotos(); using var vendedor = f.Cliente(1);
        var jpeg = Imagen(SKEncodedImageFormat.Jpeg);
        // APP1 EXIF con TIFF little-endian y una única etiqueta Orientation.
        byte[] exif = [0xff, 0xe1, 0, 34, 69, 120, 105, 102, 0, 0,
            73, 73, 42, 0, 8, 0, 0, 0, 1, 0,
            18, 1, 3, 0, 1, 0, 0, 0, (byte)orientacion, 0, 0, 0, 0, 0, 0, 0];
        var orientada = jpeg.Take(2).Concat(exif).Concat(jpeg.Skip(2)).ToArray();
        using var form = Form(orientada);
        using var r = await vendedor.PostAsync("/api/v1/propiedades/1/imagenes", form);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var foto = await vendedor.GetAsync("/api/v1/propiedades/1/imagenes/1/archivo");
        using var datos = SKData.CreateCopy(await foto.Content.ReadAsByteArrayAsync());
        using var codec = SKCodec.Create(datos);
        Assert.Equal(ancho, codec.Info.Width); Assert.Equal(alto, codec.Info.Height);
        Assert.Equal(SKEncodedOrigin.TopLeft, codec.EncodedOrigin);
    }

    [Theory]
    [InlineData("/api/v1/propiedades/999/imagenes")]
    [InlineData("/api/v1/propiedades/999/imagenes/1/archivo")]
    [InlineData("/api/v1/publicaciones/999/imagenes")]
    [InlineData("/api/v1/publicaciones/999/imagenes/1/archivo")]
    [InlineData("/api/v1/publicaciones/15/imagenes/99/archivo")]
    public async Task NoEncontradaNoExponeArchivos(string ruta)
    {
        using var f = new Fotos(); using var cliente = f.Cliente(1);
        using var r = await cliente.GetAsync(ruta); Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task ArchivoAusenteYPermisos()
    {
        using var f = new Fotos(); f.Items.Add(new(1, Guid.NewGuid().ToString("N") + ".jpg", 0));
        using var visitante = f.Cliente(); using var otro = f.Cliente(2); using var vendedor = f.Cliente(1);
        using var anonima = await visitante.GetAsync("/api/v1/propiedades/1/imagenes");
        Assert.Equal(HttpStatusCode.Unauthorized, anonima.StatusCode);
        using var ajena = await otro.GetAsync("/api/v1/propiedades/1/imagenes"); Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        using var faltante = await visitante.GetAsync("/api/v1/publicaciones/15/imagenes/1/archivo"); Assert.Equal(HttpStatusCode.NotFound, faltante.StatusCode);
        using var desconocida = await vendedor.DeleteAsync("/api/v1/propiedades/1/imagenes/99"); Assert.Equal(HttpStatusCode.NotFound, desconocida.StatusCode);
        var propias = await vendedor.GetFromJsonAsync<List<ImagenDto>>("/api/v1/propiedades/1/imagenes"); Assert.Single(propias!);
        using var archivo = Form(Imagen());
        using var noPropia = await otro.PostAsync("/api/v1/propiedades/1/imagenes", archivo);
        Assert.Equal(HttpStatusCode.NotFound, noPropia.StatusCode);
    }

    [Fact]
    public async Task LimiteNoPermiteNovenaFoto()
    {
        using var f = new Fotos(); using var vendedor = f.Cliente(1);
        for (var i = 0; i < 8; i++) f.Items.Add(new(i, "foto.jpg", i));
        using var form = Form(Imagen());
        using var r = await vendedor.PostAsync("/api/v1/propiedades/1/imagenes", form);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.False(Directory.Exists(f.Carpeta));
    }

    [Theory]
    [InlineData("vacio")][InlineData("falso")][InlineData("grande")][InlineData("pixeles")][InlineData("gif")]
    public async Task LoteInvalidoRevierteFotosYaProcesadas(string caso)
    {
        using var f = new Fotos(); using var vendedor = f.Cliente(1);
        byte[] mala = caso switch
        {
            "vacio" => [], "falso" => [1, 2, 3], "grande" => new byte[5 * 1024 * 1024 + 1],
            "pixeles" => Imagen(ancho: 12001, alto: 1),
            _ => Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7")
        };
        using var form = Form(Imagen(), mala);
        using var r = await vendedor.PostAsync("/api/v1/propiedades/1/imagenes", form);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Empty(f.Items); Assert.Empty(Directory.GetFiles(f.Carpeta));
    }

    [Fact]
    public async Task ConflictoAlGuardarLimpiaArchivoHuerfano()
    {
        using var f = new Fotos { Aceptar = false }; using var vendedor = f.Cliente(1);
        using var form = Form(Imagen(ancho: 1700));
        using var r = await vendedor.PostAsync("/api/v1/propiedades/1/imagenes", form);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Empty(f.Items); Assert.Empty(Directory.GetFiles(f.Carpeta));
    }
}
