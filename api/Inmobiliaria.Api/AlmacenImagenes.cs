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

    public AlmacenImagenes(IConfiguration config, IWebHostEnvironment entorno)
    {
        carpeta = config["Imagenes:Carpeta"] ?? Path.Combine(entorno.ContentRootPath, "App_Data", "imagenes");
        var nombre = config["Imagenes:Blob:Contenedor"] ?? "propiedades";
        if (config["Imagenes:Blob:Conexion"] is { Length: > 0 } conexion)
            contenedor = new BlobContainerClient(conexion, nombre);
        else if (config["Imagenes:Blob:Endpoint"] is { Length: > 0 } endpoint)
            contenedor = new BlobServiceClient(new Uri(endpoint), new DefaultAzureCredential()).GetBlobContainerClient(nombre);
    }

    [GeneratedRegex(@"\A[a-f0-9]{32}\.jpg\z", RegexOptions.CultureInvariant)]
    private static partial Regex NombreImagen();

    private string Ruta(string nombre)
    {
        if (!NombreImagen().IsMatch(nombre)) throw new ArgumentException("Imagen no válida.", nameof(nombre));
        return Path.Combine(carpeta, nombre);
    }

    public async Task Guardar(string nombre, Stream jpeg)
    {
        var ruta = Ruta(nombre);
        if (contenedor is not null)
        {
            await contenedor.GetBlobClient(nombre).UploadAsync(jpeg, new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = "image/jpeg" },
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
            });
            return;
        }

        Directory.CreateDirectory(carpeta);
        await using var destino = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write);
        await jpeg.CopyToAsync(destino);
    }

    public async Task<Stream?> Abrir(string nombre)
    {
        var ruta = Ruta(nombre);
        if (contenedor is not null)
        {
            try
            {
                return (await contenedor.GetBlobClient(nombre).DownloadStreamingAsync()).Value.Content;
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

    public async Task Eliminar(string nombre)
    {
        var ruta = Ruta(nombre);
        if (contenedor is not null)
            await contenedor.GetBlobClient(nombre).DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots);
        if (File.Exists(ruta)) File.Delete(ruta);
    }
}
