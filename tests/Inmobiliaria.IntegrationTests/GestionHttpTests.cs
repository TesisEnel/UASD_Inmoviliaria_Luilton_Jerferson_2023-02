using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Inmobiliaria.Application;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Inmobiliaria.Data.DatabaseFirst;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Escenario=Inmobiliaria.IntegrationTests.DetallePublicacionHttpTests.Escenario;
namespace Inmobiliaria.IntegrationTests;
[Collection("Configuracion JWT")]
public sealed class GestionHttpTests
{
    private static JsonElement Json(object? value)=>JsonSerializer.SerializeToElement(value);
    [Theory]
    [InlineData("Apartamento")][InlineData("Casa")][InlineData("Finca")][InlineData("Solar")]
    public async Task Tipos_SePuedenConsultarEnDetalleYCatalogo(string tipo)
    {
        using var e=new Escenario();e.Db.TiposPropiedad.Find(1)!.Nombre=tipo;await e.Db.SaveChangesAsync();
        using var c=e.App.CreateClient();var detalle=await c.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");
        Assert.Equal(tipo,detalle!.TipoPropiedad);Assert.Single((await c.GetFromJsonAsync<List<PublicacionResumenDto>>("/api/v1/publicaciones"))!);
        using var scope=e.App.Services.CreateScope();Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<IImagenesRepository>().PropiedadPublica(15));
    }
    [Fact]
    public async Task OlvideClave_NoEnumeraCuentasYEmiteTokenDeUnSoloUso()
    {
        using var e=new Escenario();using var c=e.App.CreateClient();using var anterior=e.Cliente(1);
        using var desconocido=await c.PostAsJsonAsync("/api/v1/auth/olvide-clave",new OlvideClaveRequest {Correo="nadie@example.test"});
        var cuerpo=await desconocido.Content.ReadAsStringAsync();Assert.Null(e.Correo.Token);
        using var conocido=await c.PostAsJsonAsync("/api/v1/auth/olvide-clave",new OlvideClaveRequest {Correo="privado@example.test"});
        Assert.Equal(HttpStatusCode.Accepted,conocido.StatusCode);Assert.Equal(cuerpo,await conocido.Content.ReadAsStringAsync());
        Assert.Equal(64,e.Correo.Token!.Length);
        using(var scope=e.App.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<InmobiliariaDbFirstContext>();
            var usuario=await db.Usuarios.FindAsync(1);Assert.NotEqual(e.Correo.Token,usuario!.RecuperacionHash);
        }
        var datos=new RestablecerClaveRequest {Correo="privado@example.test",Token=e.Correo.Token!,Password="Nueva-clave-de-prueba-2026!"};
        using var reset=await c.PostAsJsonAsync("/api/v1/auth/restablecer-clave",datos);Assert.Equal(HttpStatusCode.OK,reset.StatusCode);
        using var repetido=await c.PostAsJsonAsync("/api/v1/auth/restablecer-clave",datos);Assert.Equal(HttpStatusCode.BadRequest,repetido.StatusCode);
        using var sesionVieja=await anterior.GetAsync("/api/v1/auth/me");Assert.Equal(HttpStatusCode.Unauthorized,sesionVieja.StatusCode);
        using var login=await c.PostAsJsonAsync("/api/v1/auth/login",new LoginRequest(datos.Correo,datos.Password));
        Assert.Equal(HttpStatusCode.OK,login.StatusCode);Assert.Equal(1,(await login.Content.ReadFromJsonAsync<LoginResponse>())!.Usuario.VersionSesion);
    }
    [Fact]
    public async Task Recuperacion_RechazaTokenCaducado()
    {
        using var e=new Escenario();using var c=e.App.CreateClient();
        using var solicitud=await c.PostAsJsonAsync("/api/v1/auth/olvide-clave",new OlvideClaveRequest {Correo="privado@example.test"});
        using(var scope=e.App.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<InmobiliariaDbFirstContext>();
            (await db.Usuarios.FindAsync(1))!.RecuperacionExpiraEn=DateTime.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();
        }
        using var reset=await c.PostAsJsonAsync("/api/v1/auth/restablecer-clave",new RestablecerClaveRequest {Correo="privado@example.test",Token=e.Correo.Token!,Password="Una-clave-valida-2026!"});
        Assert.Equal(HttpStatusCode.BadRequest,reset.StatusCode);
    }
    [Fact]
    public async Task Recuperacion_NoMandaCorreoParaCuentaBloqueada()
    {
        using var e=new Escenario();e.Db.Usuarios.Find(1)!.EstadoCuenta="Bloqueada";await e.Db.SaveChangesAsync();using var c=e.App.CreateClient();
        using var respuesta=await c.PostAsJsonAsync("/api/v1/auth/olvide-clave",new OlvideClaveRequest {Correo="privado@example.test"});
        Assert.Equal(HttpStatusCode.Accepted,respuesta.StatusCode);Assert.Null(e.Correo.Token);
    }
    [Fact]
    public async Task Recuperacion_SinServicioCorreoDevuelve503()
    {
        using var e=new Escenario();e.Correo.Disponible=false;using var c=e.App.CreateClient();
        using var respuesta=await c.PostAsJsonAsync("/api/v1/auth/olvide-clave",new OlvideClaveRequest {Correo="privado@example.test"});
        Assert.Equal(HttpStatusCode.ServiceUnavailable,respuesta.StatusCode);
    }
    private static MultipartFormDataContent Foto(byte[] bytes)
    {var contenido=new MultipartFormDataContent();contenido.Add(new ByteArrayContent(bytes),"archivo","foto.png");return contenido;}
    [Fact]
    public async Task FotoAsesor_SeSubeYSoloSePublicaSiVendedorLoActiva()
    {
        using var e=new Escenario();
        await ProbarFotoAsesor(e);
    }
    [BlobLocalFact]
    public async Task FotoAsesor_BlobPermitePublicarReemplazarYOcultar()
    {
        var conexion=Environment.GetEnvironmentVariable("INMOBILIARIA_BLOB_TEST_CONNECTION")!;
        var container=new Azure.Storage.Blobs.BlobContainerClient(conexion,"prueba-perfil-"+Guid.NewGuid().ToString("N"));
        await container.CreateAsync();
        try
        {
            using var e=new Escenario(conexion,container.Name);
            await ProbarFotoAsesor(e);
            var cantidad=0;
            await foreach(var blob in container.GetBlobsAsync(Azure.Storage.Blobs.Models.BlobTraits.None,Azure.Storage.Blobs.Models.BlobStates.None,"asesores/",default))cantidad++;
            Assert.Equal(1,cantidad);
            Assert.False(Directory.Exists(e.CarpetaFotos));
        }
        finally {await container.DeleteIfExistsAsync();}
    }
    private static async Task ProbarFotoAsesor(Escenario e)
    {
        using var vendedor=e.Cliente(1);using var publico=e.App.CreateClient();
        using var bitmap=new SKBitmap(3,2);bitmap.Erase(SKColors.Green);using var imagen=SKImage.FromBitmap(bitmap);using var png=imagen.Encode(SKEncodedImageFormat.Png,90);
        using var form=Foto(png.ToArray());using var carga=await vendedor.PostAsync("/api/v1/vendedor/perfil/foto",form);
        Assert.Equal(HttpStatusCode.NoContent,carga.StatusCode);
        using var privada=await vendedor.GetAsync("/api/v1/vendedor/perfil/foto");Assert.Equal("image/jpeg",privada.Content.Headers.ContentType!.MediaType);
        var perfil=new PerfilAsesorRequest {Nombre="Agente de Nagua",TipoVendedor="Agente",Publicar=true};
        using var guardado=await vendedor.PutAsJsonAsync("/api/v1/vendedor/perfil",perfil);Assert.Equal(HttpStatusCode.NoContent,guardado.StatusCode);
        var detalle=await publico.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");
        Assert.Equal("Agente",detalle!.Asesor!.TipoVendedor);Assert.NotNull(detalle.Asesor.FotoSubidaUrl);
        using var foto=await publico.GetAsync(detalle.Asesor.FotoSubidaUrl);Assert.Equal(HttpStatusCode.OK,foto.StatusCode);
        using var reemplazo=Foto(png.ToArray());
        using var segunda=await vendedor.PostAsync("/api/v1/vendedor/perfil/foto",reemplazo);
        Assert.Equal(HttpStatusCode.NoContent,segunda.StatusCode);
        using var anterior=await publico.GetAsync(detalle.Asesor.FotoSubidaUrl);
        Assert.Equal(HttpStatusCode.NotFound,anterior.StatusCode);
        detalle=await publico.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");
        using var nueva=await publico.GetAsync(detalle!.Asesor!.FotoSubidaUrl);
        Assert.Equal(HttpStatusCode.OK,nueva.StatusCode);
        perfil.Publicar=false;using var ocultar=await vendedor.PutAsJsonAsync("/api/v1/vendedor/perfil",perfil);
        using var oculta=await publico.GetAsync(detalle.Asesor.FotoSubidaUrl);Assert.Equal(HttpStatusCode.NotFound,oculta.StatusCode);
    }
    [Fact]
    public async Task FotoAsesor_RechazaCompradorYArchivoFalso()
    {
        using var e=new Escenario();using var comprador=e.Cliente(3);using var vendedor=e.Cliente(1);
        using var contenido=Foto([1,2,3]);using var sinPermiso=await comprador.PostAsync("/api/v1/vendedor/perfil/foto",contenido);Assert.Equal(HttpStatusCode.Forbidden,sinPermiso.StatusCode);
        using var falso=Foto([1,2,3]);using var respuesta=await vendedor.PostAsync("/api/v1/vendedor/perfil/foto",falso);Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
        Assert.False(Directory.Exists(e.CarpetaFotos));
    }
    [Theory]
    [InlineData(1)][InlineData(3)][InlineData(6)]
    public async Task Panel_SoloAdmiteAdministradorCompleto(int id)
    {
        using var e=new Escenario();using var c=e.Cliente(id);using var respuesta=await c.GetAsync("/api/v1/administracion");Assert.Equal(HttpStatusCode.Forbidden,respuesta.StatusCode);
    }
    [Fact]
    public async Task Panel_ListaTablasSinExponerSecretosYRegistraEdiciones()
    {
        using var e=new Escenario();using var c=e.Cliente(5);
        var tablas=await c.GetFromJsonAsync<List<AdminTablaDto>>("/api/v1/administracion");
        Assert.Contains(tablas!,t=>t.Nombre=="Usuarios");Assert.Contains(tablas!,t=>t.Nombre=="Contratos");Assert.Contains(tablas!,t=>t.Nombre=="Pagos");
        Assert.DoesNotContain(tablas!.Single(t=>t.Nombre=="Usuarios").Columnas,p=>p.Nombre is "PasswordHash" or "RecuperacionHash" or "VersionSesion");
        var usuarios=await c.GetFromJsonAsync<AdminPaginaDto>("/api/v1/administracion/Usuarios?buscar=Vendedor");Assert.True(usuarios!.Total>0);
        Assert.DoesNotContain("PasswordHash",JsonSerializer.Serialize(usuarios));
        using var cambio=await c.PutAsJsonAsync("/api/v1/administracion/Propiedades",new AdminCambioRequest {Claves=new() {["IdPropiedad"]=Json(1)},Valores=new() {["Titulo"]=Json("Casa corregida por admin")}});
        Assert.Equal(HttpStatusCode.NoContent,cambio.StatusCode);
        var detalle=await c.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");Assert.Equal("Casa corregida por admin",detalle!.Titulo);
        var historial=await c.GetFromJsonAsync<AdminPaginaDto>("/api/v1/administracion/HistorialAcciones");Assert.Single(historial!.Filas);
    }
    [Theory]
    [InlineData("PasswordHash")][InlineData("IdUsuario")][InlineData("VersionSesion")]
    public async Task Panel_RechazaAlterarClavesYCamposInternos(string campo)
    {
        using var e=new Escenario();using var c=e.Cliente(5);
        using var respuesta=await c.PutAsJsonAsync("/api/v1/administracion/Usuarios",new AdminCambioRequest {Claves=new() {["IdUsuario"]=Json(1)},Valores=new() {[campo]=Json("alterado")}});
        Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
    }
    [Fact]
    public async Task Panel_NoPermiteDesactivarLaCuentaAdministradoraActual()
    {
        using var e=new Escenario();using var c=e.Cliente(5);
        using var respuesta=await c.PutAsJsonAsync("/api/v1/administracion/Usuarios",new AdminCambioRequest {Claves=new() {["IdUsuario"]=Json(5)},Valores=new() {["EstadoCuenta"]=Json("Bloqueada")}});
        Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
    }
    [Fact]
    public async Task Administrador_SeCreaSoloDesdeConsolaYNoDesdeRegistroPublico()
    {
        using var e=new Escenario();using(var scope=e.App.Services.CreateScope())
        {
            var servicio=scope.ServiceProvider.GetRequiredService<AdministracionService>();
            Assert.True(await servicio.CrearAdministrador("nuevo-admin@example.test","Clave-administrador-2026!"));
            Assert.False(await servicio.CrearAdministrador("nuevo-admin@example.test","Clave-administrador-2026!"));
        }
        using var c=e.App.CreateClient();using var login=await c.PostAsJsonAsync("/api/v1/auth/login",new LoginRequest("nuevo-admin@example.test","Clave-administrador-2026!"));
        Assert.Equal(HttpStatusCode.OK,login.StatusCode);Assert.Equal("Administrador",(await login.Content.ReadFromJsonAsync<LoginResponse>())!.Usuario.Rol);
        using var publico=await c.PostAsJsonAsync("/api/v1/auth/administradores",new {Correo="otro@example.test"});Assert.Equal(HttpStatusCode.NotFound,publico.StatusCode);
    }
}
