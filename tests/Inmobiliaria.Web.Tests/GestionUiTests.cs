using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
namespace Inmobiliaria.Web.Tests;
public sealed class GestionUiTests
{
    private static JsonElement Json(object? valor)=>JsonSerializer.SerializeToElement(valor);
    private sealed class ApiPrueba : HttpMessageHandler
    {
        public string? UltimaRuta {get;private set;}
        public string? Token {get;private set;}
        public AdminCambioRequest? Cambio {get;private set;}
        public DecisionRequest? Decision {get;private set;}
        public string? RutaDecision {get;private set;}
        public RestablecerClaveRequest? Clave {get;private set;}
        public bool FotoSubida {get;private set;}
        public int TotalDatos {get;set;}=1;
        public string? Consulta {get;private set;}
        public bool Error {get;set;}
        public string? CancelarRuta {get;set;}
        public bool Vendedores {get;set;}
        public string CampoEstado {get;set;}="EstadoCuenta";
        public HttpStatusCode Fallo {get;set;}=HttpStatusCode.Conflict;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            UltimaRuta=request.RequestUri!.AbsolutePath;Consulta=request.RequestUri.Query;Token=request.Headers.Authorization?.Parameter;
            if(UltimaRuta==CancelarRuta)throw new TaskCanceledException();
            if(Error)return new(Fallo) {Content=JsonContent.Create(new {mensaje="Operación rechazada"})};
            if(request.Method==HttpMethod.Put && UltimaRuta.Contains("administracion"))
            {Cambio=await request.Content!.ReadFromJsonAsync<AdminCambioRequest>(cancellationToken);return new(HttpStatusCode.NoContent);}
            if(request.Method==HttpMethod.Post)
            {
                if(UltimaRuta.EndsWith("/rechazar") || UltimaRuta.EndsWith("/aprobar")){RutaDecision=UltimaRuta;Decision=await request.Content!.ReadFromJsonAsync<DecisionRequest>(cancellationToken);}
                if(UltimaRuta.EndsWith("restablecer-clave"))Clave=await request.Content!.ReadFromJsonAsync<RestablecerClaveRequest>(cancellationToken);
                if(UltimaRuta.EndsWith("perfil/foto")){Assert.Single((MultipartFormDataContent)request.Content!);FotoSubida=true;}
                return new(HttpStatusCode.Accepted);
            }
            if(UltimaRuta.EndsWith("perfil/foto"))return new(HttpStatusCode.OK) {Content=new ByteArrayContent([1,2,3])};
            if(UltimaRuta.EndsWith("vendedor/perfil"))return new(HttpStatusCode.OK) {Content=JsonContent.Create(new PerfilAsesorDto("Ana",null,null,null,null,false))};
            var columnas=new List<AdminColumnaDto>
            {
                new(Vendedores?"IdVendedor":"IdPropiedad","entero",false,true,null,true),new("Titulo","texto",true,true,150,false),
                new("Precio","decimal",true,true,null,false),new("Activa","booleano",true,true,null,false),
                new("FechaCreacion","fecha",true,true,null,false),new("Habitaciones","entero",true,true,null,false),
                new("Descripcion","texto",true,true,1000,false),new("Nota","texto",true,false,100,false),new(CampoEstado,"texto",true,true,30,false)
            };
            object datos=UltimaRuta=="/api/v1/administracion"?new List<AdminTablaDto> {new(Vendedores?"Vendedores":"Propiedades",columnas)}:
                new AdminPaginaDto("Propiedades",1,TotalDatos,[new() { [Vendedores?"IdVendedor":"IdPropiedad"]=Json(1),["EstadoAprobacion"]=Json("Pendiente"),["Titulo"]=Json("Casa"),["Precio"]=Json(15000m),["Activa"]=Json(true),["FechaCreacion"]=Json(new DateTime(2026,1,1)),["Habitaciones"]=Json(2),["Descripcion"]=Json("Amplia"),["Nota"]=Json("Nota anterior"),[CampoEstado]=Json("Activa") }]);
            return new(HttpStatusCode.OK) {Content=JsonContent.Create(datos)};
        }
    }
    private static ApiPrueba Preparar(BunitContext context,string? rol=null)
    {
        context.JSInterop.Mode=JSRuntimeMode.Loose;var api=new ApiPrueba();var sesion=new SesionUsuario();
        if(rol is not null)sesion.Iniciar(new("token",DateTime.UtcNow.AddMinutes(30),new(1,"Ana","Perez",rol)));
        context.Services.AddSingleton(sesion);context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api) {BaseAddress=new Uri("http://localhost")}));return api;
    }
    [Fact]
    public void OlvideClave_EnvioPublicoNoRevelaExistenciaDeCuenta()
    {
        using var context=new BunitContext();var api=Preparar(context);var page=context.Render<OlvideClave>();
        page.Find("input").Change("ana@example.test");page.Find("form").Submit();
        page.WaitForAssertion(()=>Assert.Contains("Si existe una cuenta activa",page.Markup));
        Assert.Equal("/api/v1/auth/olvide-clave",api.UltimaRuta);Assert.Null(api.Token);
    }
    [Fact]
    public void Restablecer_ConfirmaClaveAntesDeEnviarTokenYContraseña()
    {
        using var context=new BunitContext();var api=Preparar(context);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/restablecer-clave?correo=ana%40example.test&token="+new string('A',64));
        var page=context.Render<RestablecerClave>();
        page.Find("#nueva-clave").Change("Nueva-clave-2026!");page.Find("#confirmar-clave").Change("otra-clave-2026!");page.Find("form").Submit();
        Assert.Null(api.Clave);Assert.Contains("Las contraseñas no coinciden",page.Markup);
        page.Find("#confirmar-clave").Change("Nueva-clave-2026!");page.Find("form").Submit();
        page.WaitForAssertion(()=>Assert.Contains("Contraseña actualizada",page.Markup));
        Assert.Equal(new string('A',64),api.Clave!.Token);Assert.Equal("ana@example.test",api.Clave.Correo);
    }
    [Fact]
    public void Restablecer_SinEnlaceMuestraComoSolicitarOtro()
    {
        using var context=new BunitContext();Preparar(context);var page=context.Render<RestablecerClave>();
        Assert.Empty(page.FindAll("form"));Assert.NotNull(page.Find("a[href='/olvide-clave']"));
    }
    [Fact]
    public void Perfil_SubeFotoConSesionYActualizaVistaPrevia()
    {
        using var context=new BunitContext();var api=Preparar(context,"Vendedor");var page=context.Render<MiPerfilAsesor>();
        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("foto","foto.png"));
        page.WaitForAssertion(()=>Assert.True(api.FotoSubida));Assert.Equal("token",api.Token);
        page.WaitForAssertion(()=>Assert.StartsWith("data:image/jpeg;base64,",page.Find(".advisor-photo").GetAttribute("src")));
    }
    [Fact]
    public void Admin_EditaValoresTipadosSinCambiarLaClaveDelRegistro()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        page.Find("#campo-Titulo").Change("Finca corregida");page.Find("#campo-Precio").Change("25000.50");page.Find("#campo-Activa").Change("false");
        page.Find("#campo-FechaCreacion").Change("2026-02-01T10:00:00");page.Find("#campo-Habitaciones").Change("3");page.Find("#campo-Descripcion").Change("Nueva descripción");page.Find("#campo-Nota").Change("");
        page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();page.Find("#confirmar-cambios").Click();page.WaitForAssertion(()=>Assert.NotNull(api.Cambio));
        Assert.Equal(1,api.Cambio!.Claves["IdPropiedad"].GetInt32());Assert.False(api.Cambio.Valores.ContainsKey("IdPropiedad"));
        Assert.Equal(25000.50m,api.Cambio.Valores["Precio"].GetDecimal());Assert.False(api.Cambio.Valores["Activa"].GetBoolean());
        Assert.Equal(JsonValueKind.Null,api.Cambio.Valores["Nota"].ValueKind);Assert.Contains("registrados en el historial",page.Markup);
    }
    [Fact]
    public void Admin_SinCambiosNoEnviaMutacion()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();Assert.Null(api.Cambio);Assert.Contains("No hay cambios",page.Markup);
    }
    [Fact]
    public void Panel_NoSeMuestraAlComprador()
    {
        using var context=new BunitContext();var api=Preparar(context,"Comprador");var page=context.Render<Administracion>();
        Assert.Empty(page.FindAll("select"));Assert.Null(api.UltimaRuta);
    }
    [Fact]
    public void Panel_ErrorDePermisosNoAnunciaCargaPermanente()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.Error=true;api.Fallo=HttpStatusCode.Forbidden;
        var page=context.Render<Administracion>();Assert.Contains("No tienes permiso",page.Markup);Assert.DoesNotContain("Cargando panel",page.Markup);
    }

    [Fact]
    public void Admin_NoAnunciaGuardadoSiLaApiRechazaLaEdicion()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        page.Find("#campo-Titulo").Change("Corrección pendiente");api.Error=true;
        page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();page.Find("#confirmar-cambios").Click();
        page.WaitForAssertion(()=>Assert.Contains("Operación rechazada",page.Markup));Assert.DoesNotContain("Cambios guardados",page.Markup);
        Assert.NotNull(page.Find("#campo-Titulo"));
    }
    [Fact]
    public void Admin_BusquedaReiniciaPaginaYPermiteRecorrerResultados()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.TotalDatos=45;var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Siguiente").Click();
        page.WaitForAssertion(()=>Assert.Contains("pagina=2",api.Consulta));
        page.FindAll("button").Single(b=>b.TextContent=="Anterior").Click();page.WaitForAssertion(()=>Assert.Contains("pagina=1",api.Consulta));
        page.Find("#admin-buscar").Change("Casa Nagua");page.FindAll("button").Single(b=>b.TextContent=="Buscar / actualizar").Click();
        page.WaitForAssertion(()=>Assert.Contains("buscar=Casa%20Nagua",api.Consulta));Assert.Contains("pagina=1",api.Consulta);
    }
    [Fact]
    public void Admin_EntradaNumericaInvalidaNoSeEnviaALaApi()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        page.Find("#campo-Habitaciones").Change("no-numero");page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();
        Assert.Null(api.Cambio);Assert.Contains("Revisa el formato",page.Markup);
    }
    [Fact]
    public void OlvideClave_ErrorDeServicioNoAnunciaEnvio()
    {
        using var context=new BunitContext();var api=Preparar(context);api.Error=true;api.Fallo=HttpStatusCode.ServiceUnavailable;
        var page=context.Render<OlvideClave>();page.Find("input").Change("ana@example.test");page.Find("form").Submit();
        page.WaitForAssertion(()=>Assert.Contains("Operación rechazada",page.Markup));Assert.DoesNotContain("Si existe una cuenta activa",page.Markup);
    }
    [Theory]
    [InlineData("/api/v1/administracion", "El panel tardó demasiado")]
    [InlineData("/api/v1/administracion/Usuarios", "No se pudo cargar el listado")]
    public void Admin_CancelacionDeConsultaMuestraErrorSinCargaPermanente(string ruta,string mensaje)
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.CancelarRuta=ruta;
        var page=context.Render<Administracion>();
        page.WaitForAssertion(()=>Assert.Contains(mensaje,page.Markup));
    }
    [Fact]
    public void Admin_EnteroFueraDeRangoNoEnviaMutacion()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        page.Find("#campo-Habitaciones").Change("99999999999999999999999");
        page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();
        Assert.Null(api.Cambio);Assert.Contains("supera el límite",page.Markup);
    }
    [Theory]
    [InlineData(false)][InlineData(true)]
    public void Admin_AprobarVendedorSoloAnunciaExitoSiLaApiLoAcepta(bool error)
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.Vendedores=true;
        var page=context.Render<Administracion>();page.Find("#admin-tabla").Change("Vendedores");
        api.Error=error;
        page.FindAll("button").Single(b=>b.TextContent=="Aprobar vendedor").Click();page.Find("#confirmar-vendedor").Click();
        page.WaitForAssertion(()=>Assert.Contains(error?"Operación rechazada":"Vendedor aprobado.",page.Markup));
        Assert.Equal("token",api.Token);
        if(error)Assert.DoesNotContain("Vendedor aprobado.",page.Markup);
    }

    [Fact]
    public void Admin_RevisionNoGuardaHastaConfirmarYPermiteVolver()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Propiedades");page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        Assert.Equal(5,page.Find("#campo-EstadoCuenta").Children.Length);
        page.Find("#campo-EstadoCuenta").Change("Bloqueada");
        page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();
        Assert.Null(api.Cambio);Assert.Contains("Activa → Bloqueada",page.Find("#confirmacion-cambios").ParentElement!.TextContent);
        page.FindAll("button").Single(b=>b.TextContent=="Volver a editar").Click();
        Assert.Null(api.Cambio);Assert.NotNull(page.Find("#campo-EstadoCuenta"));
        page.FindAll("button").Single(b=>b.TextContent=="Guardar cambios").Click();page.Find("#confirmar-cambios").Click();
        page.WaitForAssertion(()=>Assert.Equal("Bloqueada",api.Cambio!.Valores["EstadoCuenta"].GetString()));
    }
    [Fact]
    public void Admin_RechazoExigeMotivoYEnviaDecisionConToken()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.Vendedores=true;var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Vendedores");
        page.FindAll("button").Single(b=>b.TextContent=="Rechazar vendedor").Click();page.Find("#confirmar-vendedor").Click();
        Assert.Null(api.Decision);Assert.Contains("Indica el motivo",page.Markup);
        page.Find("#admin-motivo").Change("   Documentación incompleta   ");page.Find("#confirmar-vendedor").Click();
        page.WaitForAssertion(()=>Assert.Contains("Vendedor rechazado.",page.Markup));
        Assert.Equal("Documentación incompleta",api.Decision!.Motivo);Assert.Equal("/api/v1/admin/vendedores/1/rechazar",api.RutaDecision);Assert.Equal("token",api.Token);
    }
    [Fact]
    public void Admin_CancelarDecisionNoEnviaYMotivoLargoSeRechaza()
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.Vendedores=true;var page=context.Render<Administracion>();
        page.Find("#admin-tabla").Change("Vendedores");page.FindAll("button").Single(b=>b.TextContent=="Rechazar vendedor").Click();
        page.Find("#admin-motivo").Change(new string('x',1001));page.Find("#confirmar-vendedor").Click();
        Assert.Null(api.Decision);Assert.Contains("hasta 1000",page.Markup);
        page.FindAll("button").Single(b=>b.TextContent=="Cancelar decisión").Click();Assert.Empty(page.FindAll("#confirmar-vendedor"));Assert.Null(api.Decision);
    }

    [Theory]
    [InlineData("EstadoPropiedad",5)][InlineData("EstadoPublicacion",6)]
    [InlineData("EstadoAprobacion",3)][InlineData("TipoVendedor",3)]
    [InlineData("TipoOperacion",1)][InlineData("Moneda",2)][InlineData("NivelPermiso",3)]
    public void Admin_EstadosOfrecenOpcionesDelContrato(string campo,int cantidad)
    {
        using var context=new BunitContext();var api=Preparar(context,"Administrador");api.CampoEstado=campo;
        var page=context.Render<Administracion>();page.Find("#admin-tabla").Change("Propiedades");
        page.FindAll("button").Single(b=>b.TextContent=="Editar").Click();
        Assert.Equal(cantidad,page.Find("#campo-"+campo).Children.Length);
    }

}
