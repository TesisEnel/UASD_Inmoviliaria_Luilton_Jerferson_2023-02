using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Inmobiliaria.Contracts;
using SkiaSharp;
using Escenario=Inmobiliaria.IntegrationTests.DetallePublicacionHttpTests.Escenario;
namespace Inmobiliaria.IntegrationTests;
[Collection("Configuracion JWT")]
public sealed class ValidacionesGestionHttpTests
{
    private static JsonElement Json(object? value)=>JsonSerializer.SerializeToElement(value);
    private static AdminCambioRequest Cambio(string clave,int id,string campo,object? valor)=>new() {Claves=new() {[clave]=Json(id)},Valores=new() {[campo]=Json(valor)}};
    [Theory]
    [InlineData("Propiedades","IdPropiedad","Titulo","numero")]
    [InlineData("Propiedades","IdPropiedad","Titulo","nulo")]
    [InlineData("Propiedades","IdPropiedad","Titulo","largo")]
    [InlineData("Propiedades","IdPropiedad","MetrosCuadrados","cero")]
    [InlineData("Propiedades","IdPropiedad","IdVendedor","cero")]
    [InlineData("Publicaciones","IdPublicacion","Precio","negativo")]
    [InlineData("Publicaciones","IdPublicacion","EstadoPublicacion","estado")]
    [InlineData("Usuarios","IdUsuario","Correo","correo")]
    public async Task Administracion_RechazaValoresInvalidosSinGuardar(string tabla,string clave,string campo,string caso)
    {
        using var e=new Escenario();using var c=e.Cliente(5);
        object? valor=caso switch {"numero"=>123,"nulo"=>null,"largo"=>new string('x',151),"cero"=>0,"negativo"=>-1,"estado"=>"Incorrecto",_=>"no-es-correo"};
        using var respuesta=await c.PutAsJsonAsync("/api/v1/administracion/"+tabla,Cambio(clave,tabla=="Publicaciones"?15:1,campo,valor));
        Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
        var historial=await c.GetFromJsonAsync<AdminPaginaDto>("/api/v1/administracion/HistorialAcciones");Assert.Empty(historial!.Filas);
    }
    [Fact]
    public async Task Administracion_ClavesYTablasDesconocidasSeRechazan()
    {
        using var e=new Escenario();using var c=e.Cliente(5);
        using var tabla=await c.GetAsync("/api/v1/administracion/NoExiste");Assert.Equal(HttpStatusCode.BadRequest,tabla.StatusCode);
        using var pagina=await c.GetAsync("/api/v1/administracion/Usuarios?pagina=0");Assert.Equal(HttpStatusCode.BadRequest,pagina.StatusCode);
        using var claves=await c.PutAsJsonAsync("/api/v1/administracion/Usuarios",new AdminCambioRequest {Valores=new(){["Nombre"]=Json("Ana")}});Assert.Equal(HttpStatusCode.BadRequest,claves.StatusCode);
        using var vacio=await c.PutAsJsonAsync("/api/v1/administracion/Usuarios",new AdminCambioRequest {Claves=new(){["IdUsuario"]=Json(1)}});Assert.Equal(HttpStatusCode.BadRequest,vacio.StatusCode);
        using var inexistente=await c.PutAsJsonAsync("/api/v1/administracion/Usuarios",Cambio("IdUsuario",999,"Nombre","Ana"));Assert.Equal(HttpStatusCode.NotFound,inexistente.StatusCode);
    }
    [Fact]
    public async Task Administracion_PuedeVaciarCampoOpcionalYExigeValoresValidos()
    {
        using var e=new Escenario();using var c=e.Cliente(5);
        using var respuesta=await c.PutAsJsonAsync("/api/v1/administracion/Publicaciones",Cambio("IdPublicacion",15,"Deposito",null));Assert.Equal(HttpStatusCode.NoContent,respuesta.StatusCode);
        var detalle=await c.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");Assert.Null(detalle!.Deposito);
        using var quitarPermiso=await c.PutAsJsonAsync("/api/v1/administracion/Administradores",Cambio("IdAdministrador",1,"NivelPermiso","Moderador"));Assert.Equal(HttpStatusCode.BadRequest,quitarPermiso.StatusCode);
    }
    [Fact]
    public async Task Administracion_CambiarCorreoInvalidaSesionAnterior()
    {
        using var e=new Escenario();using var admin=e.Cliente(5);using var vendedor=e.Cliente(1);
        using var cambio=await admin.PutAsJsonAsync("/api/v1/administracion/Usuarios",Cambio("IdUsuario",1,"Correo","correo-nuevo@example.test"));Assert.Equal(HttpStatusCode.NoContent,cambio.StatusCode);
        using var perfil=await vendedor.GetAsync("/api/v1/auth/me");Assert.Equal(HttpStatusCode.Unauthorized,perfil.StatusCode);
    }
    [Theory]
    [InlineData(1,false)][InlineData(2,false)][InlineData(3,false)][InlineData(4,false)]
    [InlineData(5,true)][InlineData(6,true)][InlineData(7,true)][InlineData(8,true)]
    public async Task FotoAsesor_NormalizaOrientacionDeFotografiasDelTelefono(int orientacion,bool girada)
    {
        using var e=new Escenario();using var c=e.Cliente(1);
        using var bitmap=new SKBitmap(3,2);bitmap.Erase(SKColors.Green);using var imagen=SKImage.FromBitmap(bitmap);using var jpeg=imagen.Encode(SKEncodedImageFormat.Jpeg,90);
        var exif=Convert.FromHexString("45786966000049492A0008000000010012010300010000000100000000000000");exif[24]=(byte)orientacion;
        byte[] foto=[0xFF,0xD8,0xFF,0xE1,0x00,0x22,..exif,..jpeg.ToArray().Skip(2)];
        using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(foto),"archivo","foto.jpg");
        using var subida=await c.PostAsync("/api/v1/vendedor/perfil/foto",form);Assert.Equal(HttpStatusCode.NoContent,subida.StatusCode);
        var bytes=await c.GetByteArrayAsync("/api/v1/vendedor/perfil/foto");using var datos=SKData.CreateCopy(bytes);using var codec=SKCodec.Create(datos);
        Assert.NotNull(codec);Assert.Equal(girada?2:3,codec.Info.Width);Assert.Equal(girada?3:2,codec.Info.Height);Assert.Equal(SKEncodedOrigin.TopLeft,codec.EncodedOrigin);
    }
    [Theory]
    [InlineData(0)][InlineData(5*1024*1024+1)]
    public async Task FotoAsesor_RechazaArchivoVacioOExcesivo(int cantidad)
    {
        using var e=new Escenario();using var c=e.Cliente(1);using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(new byte[cantidad]),"archivo","foto.jpg");
        using var respuesta=await c.PostAsync("/api/v1/vendedor/perfil/foto",form);Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
    }
    [Fact]
    public async Task FotoAsesor_RechazaDimensionesExcesivasAntesDeDecodificar()
    {
        using var e=new Escenario();using var c=e.Cliente(1);using var bitmap=new SKBitmap(12001,2);bitmap.Erase(SKColors.Blue);
        using var imagen=SKImage.FromBitmap(bitmap);using var png=imagen.Encode(SKEncodedImageFormat.Png,90);using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(png.ToArray()),"archivo","foto.png");
        using var respuesta=await c.PostAsync("/api/v1/vendedor/perfil/foto",form);Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
    }
}
