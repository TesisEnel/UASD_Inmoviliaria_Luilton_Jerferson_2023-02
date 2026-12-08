using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.Web.Tests;

public sealed class ClaveYEliminarTests
{
    private sealed class ClaveModelo { public string Password {get;set;}=""; }

    [Fact]
    public void Ojito_EsOpcionalConservaLoDigitadoYNoEnviaFormulario()
    {
        using var context=new BunitContext();var modelo=new ClaveModelo();
        var campo=context.Render<CampoClave>(p=>p.Add(x=>x.Value,modelo.Password)
            .Add(x=>x.ValueExpression,()=>modelo.Password)
            .Add(x=>x.ValueChanged,valor=>modelo.Password=valor));
        Assert.Equal("password",campo.Find("input").GetAttribute("type"));
        Assert.Equal("button",campo.Find("button").GetAttribute("type"));
        campo.Find("input").Input("Clave-de-prueba-2026!");
        Assert.Equal("Clave-de-prueba-2026!",modelo.Password);
        campo.Find("button").Click();
        Assert.Equal("text",campo.Find("input").GetAttribute("type"));
        Assert.Equal("true",campo.Find("button").GetAttribute("aria-pressed"));
        Assert.Equal("Ocultar contraseña",campo.Find("button").GetAttribute("aria-label"));
        Assert.Equal(modelo.Password,campo.Find("input").GetAttribute("value"));
        campo.Find("button").Click();Assert.Equal("password",campo.Find("input").GetAttribute("type"));
        Assert.Equal("false",campo.Find("button").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Ojito_SeDeshabilitaDuranteEnvio()
    {
        using var context=new BunitContext();var modelo=new ClaveModelo();
        var campo=context.Render<CampoClave>(p=>p.Add(x=>x.Value,"").Add(x=>x.ValueExpression,()=>modelo.Password).Add(x=>x.Disabled,true));
        Assert.True(campo.Find("button").HasAttribute("disabled"));Assert.True(campo.Find("input").HasAttribute("disabled"));
    }

    private sealed class ApiPrueba : HttpMessageHandler
    {
        public HttpStatusCode EstadoEliminar {get;set;}=HttpStatusCode.NoContent;
        public string? Mutacion {get;private set;}
        public string? Token {get;private set;}
        public bool Eliminada {get;private set;}
        public int Consultas {get;private set;}
        public TaskCompletionSource<bool>? Esperar {get;set;}
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            var ruta=request.RequestUri!.AbsolutePath;
            if(request.Method==HttpMethod.Delete || request.Method==HttpMethod.Post)
            {
                Mutacion=ruta;Token=request.Headers.Authorization?.Parameter;
                if(Esperar is not null)await Esperar.Task;
                if(EstadoEliminar==HttpStatusCode.NoContent)Eliminada=true;
                return new(EstadoEliminar){Content=JsonContent.Create(new {mensaje="Hay contratos activos; no se puede eliminar."})};
            }
            Consultas++;
            object datos=ruta switch
            {
                "/api/v1/propiedades" => Eliminada?Array.Empty<PropiedadDto>():new[]{new PropiedadDto {IdPropiedad=12,Titulo="Casa de prueba"}},
                "/api/v1/propiedades/archivadas" => Array.Empty<PropiedadDto>(),
                "/api/v1/publicaciones/mias" => new[]{new PublicacionGestionDto(8,12,"Casa de prueba","Publicada",10000,"DOP")},
                _=>throw new InvalidOperationException(ruta)
            };
            return new(HttpStatusCode.OK){Content=JsonContent.Create(datos)};
        }
    }
    private static SesionUsuario Preparar(BunitContext context,ApiPrueba api,string? rol="Vendedor")
    {
        var sesion=new SesionUsuario();if(rol is not null)sesion.Iniciar(new("token-vendedor",DateTime.UtcNow.AddMinutes(20),new(7,"Ana","Perez",rol)));
        context.Services.AddSingleton(sesion);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api){BaseAddress=new Uri("http://localhost")}));
        return sesion;
    }

    [Fact]
    public void Vendedor_EliminaDesdeListadoConSuTokenYLaFilaDesaparece()
    {
        using var context=new BunitContext();var api=new ApiPrueba();Preparar(context,api);
        var page=context.Render<MisPropiedades>();
        page.WaitForAssertion(()=>Assert.Single(page.FindAll("button[aria-label='Eliminar Casa de prueba']")));
        page.Find("button[aria-label='Eliminar Casa de prueba']").Click();
        page.WaitForAssertion(()=>Assert.Empty(page.FindAll("tbody tr")));
        Assert.Equal("/api/v1/propiedades/12",api.Mutacion);Assert.Equal("token-vendedor",api.Token);
        Assert.Contains("Se eliminó del catálogo",page.Markup);Assert.NotEmpty(page.FindAll("a[href='/archivo']"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict,"Hay contratos activos")]
    [InlineData(HttpStatusCode.Unauthorized,"sesión")]
    [InlineData(HttpStatusCode.Forbidden,"permiso")]
    public void Eliminacion_RechazadaConservaLaFilaYMuestraError(HttpStatusCode estado,string error)
    {
        using var context=new BunitContext();var api=new ApiPrueba{EstadoEliminar=estado};Preparar(context,api);
        var page=context.Render<MisPropiedades>();page.WaitForAssertion(()=>Assert.Single(page.FindAll("tbody tr")));
        page.Find("button[aria-label='Eliminar Casa de prueba']").Click();
        page.WaitForAssertion(()=>Assert.Contains(error,page.Find("[role='alert']").TextContent,StringComparison.OrdinalIgnoreCase));
        Assert.Single(page.FindAll("tbody tr"));Assert.DoesNotContain("Se eliminó del catálogo",page.Markup);
    }

    [Theory]
    [InlineData(null)][InlineData("Comprador")][InlineData("Administrador")]
    public void OtrosRoles_NoRecibenBotonNiConsultanPropiedades(string? rol)
    {
        using var context=new BunitContext();var api=new ApiPrueba();Preparar(context,api,rol);
        var page=context.Render<MisPropiedades>();Assert.Empty(page.FindAll("button[aria-label]"));Assert.Equal(0,api.Consultas);
    }

    [Fact]
    public async Task Eliminacion_DeshabilitaBotonesYNoAnunciaExitoEnOtraSesion()
    {
        using var context=new BunitContext();var api=new ApiPrueba{Esperar=new(TaskCreationOptions.RunContinuationsAsynchronously)};
        var sesion=Preparar(context,api);var page=context.Render<MisPropiedades>();
        page.WaitForAssertion(()=>Assert.Single(page.FindAll("tbody tr")));
        var tarea=page.Find("button[aria-label='Eliminar Casa de prueba']").ClickAsync(new());
        page.WaitForAssertion(()=>Assert.True(page.Find("button[aria-label='Eliminar Casa de prueba']").HasAttribute("disabled")));
        await page.InvokeAsync(()=>sesion.Cerrar());api.Esperar.SetResult(true);await tarea;
        page.WaitForAssertion(()=>Assert.DoesNotContain("Se eliminó del catálogo",page.Markup));
        Assert.Empty(page.FindAll("tbody tr"));
    }

    [Fact]
    public void Archivo_OfreceEliminarAnuncioSinEliminarLaPropiedad()
    {
        using var context=new BunitContext();var api=new ApiPrueba();Preparar(context,api);
        var page=context.Render<Archivo>();
        page.WaitForAssertion(()=>Assert.Single(page.FindAll("button"),b=>b.TextContent=="Eliminar publicación"));
        page.FindAll("button").Single(b=>b.TextContent=="Eliminar publicación").Click();
        page.WaitForAssertion(()=>Assert.Equal("/api/v1/publicaciones/8/retirar",api.Mutacion));Assert.Equal("token-vendedor",api.Token);
    }

    [Theory]
    [InlineData("comprador")][InlineData("vendedor")]
    public void Registro_OfreceOjitoSinEnviarFormulario(string tipo)
    {
        using var context=new BunitContext();var api=new ApiPrueba();Preparar(context,api,null);
        var page=context.Render<Registro>(p=>p.Add(x=>x.Tipo,tipo));
        page.Find(".password-toggle").Click();Assert.Equal("text",page.Find("#registro-clave").GetAttribute("type"));Assert.Null(api.Mutacion);
    }

    [Fact]
    public void Recuperacion_TieneOjitoIndependienteEnCadaCampo()
    {
        using var context=new BunitContext();var api=new ApiPrueba();Preparar(context,api,null);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/restablecer-clave?correo=ana%40example.test&token="+new string('A',64));
        var page=context.Render<RestablecerClave>();page.FindAll(".password-toggle")[0].Click();
        Assert.Equal("text",page.Find("#nueva-clave").GetAttribute("type"));Assert.Equal("password",page.Find("#confirmar-clave").GetAttribute("type"));Assert.Null(api.Mutacion);
    }
}
