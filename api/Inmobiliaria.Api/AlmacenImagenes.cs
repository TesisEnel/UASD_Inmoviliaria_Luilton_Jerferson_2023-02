using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using System.Text.RegularExpressions;

namespace Inmobiliaria.Api;

public sealed partial class AlmacenImagenes
{
    private readonly BlobContainerClient? contenedor;
    private readonly string carpeta;
    private readonly string carpetaAsesores;

    public AlmacenImagenes(IConfiguration config, IWebHostEnvironment entorno)
    {
        carpeta = config["Imagenes:Carpeta"] ?? Path.Combine(entorno.ContentRootPath, "App_Data", "imagenes");
        carpetaAsesores = config["Imagenes:CarpetaAsesores"] ?? Path.Combine(entorno.ContentRootPath, "App_Data", "asesores");
        var nombre = config["Imagenes:Blob:Contenedor"] ?? "propiedades";
        if (config["Imagenes:Blob:Conexion"] is { Length: > 0 } conexion)
            contenedor = new BlobContainerClient(conexion, nombre);
        else if (config["Imagenes:Blob:Endpoint"] is { Length: > 0 } endpoint)
            contenedor = new BlobServiceClient(new Uri(endpoint), new DefaultAzureCredential()).GetBlobContainerClient(nombre);
    }

    [GeneratedRegex(@"\A[a-f0-9]{32}\.jpg\z", RegexOptions.CultureInvariant)]
    private static partial Regex NombreImagen();

    private string Ruta(string nombre, bool asesor)
    {
        if (!NombreImagen().IsMatch(nombre)) throw new ArgumentException("Imagen no válida.", nameof(nombre));
        return Path.Combine(asesor ? carpetaAsesores : carpeta, nombre);
    }

    public Task Guardar(string nombre, Stream jpeg) => Guardar(nombre, jpeg, false);
    public Task GuardarAsesor(string nombre, Stream jpeg) => Guardar(nombre, jpeg, true);

    private async Task Guardar(string nombre, Stream jpeg, bool asesor)
    {
        var ruta = Ruta(nombre, asesor);
        if (contenedor is not null)
        {
            await contenedor.GetBlobClient(asesor ? "asesores/" + nombre : nombre).UploadAsync(jpeg, new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = "image/jpeg" },
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
            });
            return;
        }

        Directory.CreateDirectory(asesor ? carpetaAsesores : carpeta);
        await using var destino = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write);
        await jpeg.CopyToAsync(destino);
    }

    public Task<Stream?> Abrir(string nombre) => Abrir(nombre, false);
    public Task<Stream?> AbrirAsesor(string nombre) => Abrir(nombre, true);

    private async Task<Stream?> Abrir(string nombre, bool asesor)
    {
        var ruta = Ruta(nombre, asesor);
        if (contenedor is not null)
        {
            try
            {
                return (await contenedor.GetBlobClient(asesor ? "asesores/" + nombre : nombre).DownloadStreamingAsync()).Value.Content;
            }
            catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.BlobNotFound.ToString())
            {
                // Una imagen anterior a la migración todavía puede estar en disco.
            }
        }

        try { return File.OpenRead(ruta); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public Task Eliminar(string nombre) => Eliminar(nombre, false);
    public Task EliminarAsesor(string nombre) => Eliminar(nombre, true);

    private async Task Eliminar(string nombre, bool asesor)
    {
        var ruta = Ruta(nombre, asesor);
        if (contenedor is not null)
            await contenedor.GetBlobClient(asesor ? "asesores/" + nombre : nombre).DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots);
        if (File.Exists(ruta)) File.Delete(ruta);
    }
}
