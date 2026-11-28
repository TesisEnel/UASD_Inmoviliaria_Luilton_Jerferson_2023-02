using System.Text.RegularExpressions;
using Inmobiliaria.Application;
using Inmobiliaria.Application.Persistencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SkiaSharp;
namespace Inmobiliaria.Api.Controllers;
[ApiController, Route("api/v1")]
public sealed partial class FotoAsesorController(PerfilAsesorService perfiles, IPerfilAsesorRepository repositorio, IWebHostEnvironment entorno, IConfiguration config) : ControllerBase
{
    private string Carpeta => config["Imagenes:CarpetaAsesores"] ?? Path.Combine(entorno.ContentRootPath,"App_Data","asesores");
    [GeneratedRegex(@"\A[a-f0-9]{32}\.jpg\z",RegexOptions.CultureInvariant,100)]
    private static partial Regex NombreValido();
    private string Ruta(string nombre)
    {
        if(!NombreValido().IsMatch(nombre))throw new ArgumentException("Foto no válida.");
        return Path.Combine(Carpeta,nombre);
    }
    [Authorize, HttpPost("vendedor/perfil/foto"), RequestSizeLimit(8*1024*1024), RequestFormLimits(MultipartBodyLengthLimit=8*1024*1024)]
    public async Task<IActionResult> Subir([FromForm] IFormFile archivo)
    {
        var anterior=await perfiles.Foto(User); // Comprueba identidad y rol antes de procesar el archivo.
        if(archivo.Length is <=0 or >5*1024*1024)return BadRequest(new {mensaje="Selecciona una foto de hasta 5 MB."});
        await using var input=archivo.OpenReadStream();
        using var data=SKData.Create(input); using var codec=SKCodec.Create(data);
        if(codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            return BadRequest(new {mensaje="Selecciona una imagen JPG, PNG o WebP válida."});
        var info=codec.Info;
        if(info.Width<=0 || info.Height<=0 || (long)info.Width*info.Height>24_000_000 || info.Width>12000 || info.Height>12000)
            return BadRequest(new {mensaje="La imagen supera el tamaño permitido de 24 megapíxeles."});
        using var bitmap=SKBitmap.Decode(codec);
        if(bitmap is null)return BadRequest(new {mensaje="La imagen está dañada."});
        var girada=codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var ancho=girada?info.Height:info.Width;var alto=girada?info.Width:info.Height;
        var escala=Math.Min(1d,800d/Math.Max(ancho,alto));
        using var surface=SKSurface.Create(new SKImageInfo(Math.Max(1,(int)(ancho*escala)),Math.Max(1,(int)(alto*escala))));
        var canvas=surface.Canvas;canvas.Clear(SKColors.White);canvas.Scale((float)escala);
        switch(codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight:canvas.Translate(ancho,0);canvas.Scale(-1,1);break;
            case SKEncodedOrigin.BottomRight:canvas.Translate(ancho,alto);canvas.RotateDegrees(180);break;
            case SKEncodedOrigin.BottomLeft:canvas.Translate(0,alto);canvas.Scale(1,-1);break;
            case SKEncodedOrigin.LeftTop:canvas.RotateDegrees(90);canvas.Scale(1,-1);break;
            case SKEncodedOrigin.RightTop:canvas.Translate(ancho,0);canvas.RotateDegrees(90);break;
            case SKEncodedOrigin.RightBottom:canvas.Translate(ancho,alto);canvas.RotateDegrees(90);canvas.Scale(-1,1);break;
            case SKEncodedOrigin.LeftBottom:canvas.Translate(0,alto);canvas.RotateDegrees(270);break;
        }
        canvas.DrawBitmap(bitmap,0,0,new SKSamplingOptions(SKFilterMode.Linear));
        using var imagen=surface.Snapshot();using var jpeg=imagen.Encode(SKEncodedImageFormat.Jpeg,85);
        var nombre=Guid.NewGuid().ToString("N")+".jpg";Directory.CreateDirectory(Carpeta);
        await System.IO.File.WriteAllBytesAsync(Ruta(nombre),jpeg.ToArray());
        var guardado=false;
        try
        {
            guardado=await perfiles.GuardarFoto(User,nombre);
            if(guardado && anterior is not null && NombreValido().IsMatch(anterior))System.IO.File.Delete(Ruta(anterior));
            return guardado?NoContent():NotFound();
        }
        finally {if(!guardado)System.IO.File.Delete(Ruta(nombre));}
    }
    [Authorize,HttpGet("vendedor/perfil/foto")]
    public async Task<IActionResult> Propia()
    {
        var foto=await perfiles.Foto(User);return foto is null?NotFound():Archivo(foto);
    }
    [HttpGet("asesores/{id:int:min(1)}/foto/{nombre}")]
    public async Task<IActionResult> Publica(int id,string nombre) =>
        !NombreValido().IsMatch(nombre) || !await repositorio.FotoVisible(id,nombre,DateTime.UtcNow)?NotFound():Archivo(nombre);
    private IActionResult Archivo(string nombre)
    {
        var ruta=Ruta(nombre);if(!System.IO.File.Exists(ruta))return NotFound();
        Response.Headers.CacheControl="no-store";
        return PhysicalFile(ruta,"image/jpeg");
    }
}
