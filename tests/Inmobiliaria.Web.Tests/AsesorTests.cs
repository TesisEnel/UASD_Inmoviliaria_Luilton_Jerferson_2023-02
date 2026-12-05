using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.Web.Tests;

public sealed class AsesorTests
{
    [Fact]
    public void Tarjeta_UsaContactosPublicosYEnlacesCorrectos()
    {
        using var context=new BunitContext();
        Preparar(context,null);
        var page=context.Render<TarjetaAsesor>(p=>p.Add(x=>x.Asesor,new AsesorPublicoDto("Ana","Asesora de alquileres","+1 (809) 555-1234","ana@example.test","https://images.example.test/foto.jpg")));
        Assert.Contains("Ana",page.Find("h2").TextContent);
        Assert.NotNull(page.Find("a[href='https://wa.me/18095551234']"));
        Assert.NotNull(page.Find("a[href='tel:+18095551234']"));
        Assert.NotNull(page.Find("a[href='mailto:ana@example.test']"));
        Assert.Equal("https://images.example.test/foto.jpg",page.Find("img").GetAttribute("src"));
    }
    [Fact]
    public void Tarjeta_SinFotoNiContactosNoInventaDatos()
    {
        using var context=new BunitContext();
        Preparar(context,null);
        var page=context.Render<TarjetaAsesor>(p=>p.Add(x=>x.Asesor,new AsesorPublicoDto("Ana",null,null,null,null)));
        Assert.NotNull(page.Find(".advisor-avatar"));Assert.Empty(page.FindAll("a"));Assert.Empty(page.FindAll("img"));
    }
    private sealed class ApiPerfil : HttpMessageHandler
    {
        public PerfilAsesorRequest? Guardado { get; private set; }
        public string? Token { get; private set; }
        public HttpStatusCode Estado { get; set; } = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            Token=request.Headers.Authorization?.Parameter;
            if(request.Method==HttpMethod.Put)
            {
                Guardado=await request.Content!.ReadFromJsonAsync<PerfilAsesorRequest>(cancellationToken);
                return new(Estado==HttpStatusCode.OK ? HttpStatusCode.NoContent : Estado) { Content=JsonContent.Create(new {mensaje="No se pudo guardar"}) };
            }
            return new(Estado) { Content=JsonContent.Create(new PerfilAsesorDto("Ana Perez",null,null,null,null,false)) };
        }
    }
    private static ApiPerfil Preparar(BunitContext context,string? rol)
    {
        context.JSInterop.Mode=JSRuntimeMode.Loose;
        var api=new ApiPerfil();var sesion=new SesionUsuario();
        if(rol is not null)sesion.Iniciar(new("token-prueba",DateTime.UtcNow.AddMinutes(30),new(1,"Ana","Perez",rol)));
        context.Services.AddSingleton(sesion);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api) {BaseAddress=new Uri("http://localhost")}));
        return api;
    }
    [Fact]
    public void Vendedor_CompletaYGuardaPerfilConSesion()
    {
        using var context=new BunitContext();var api=Preparar(context,"Vendedor");
        var page=context.Render<MiPerfilAsesor>();
        page.Find("#asesor-nombre").Change("Inmobiliaria Nagua");page.Find("#asesor-telefono").Change("+18095551234");
        page.Find("#asesor-correo").Change("contacto@example.test");page.Find("#asesor-foto").Change("https://images.example.test/foto.jpg");page.Find("#asesor-presentacion").Change("Alquileres en Nagua");page.Find("#asesor-publicar").Change(true);
        page.Find("form").Submit();page.WaitForAssertion(()=>Assert.Contains("Perfil guardado",page.Markup));
        Assert.Equal("token-prueba",api.Token);Assert.Equal("Inmobiliaria Nagua",api.Guardado!.Nombre);Assert.True(api.Guardado.Publicar);
        Assert.Equal("contacto@example.test",api.Guardado.Correo);Assert.Equal("https://images.example.test/foto.jpg",page.Find(".advisor-photo").GetAttribute("src"));
    }
    [Theory]
    [InlineData(null)]
    [InlineData("Comprador")]
    public void Perfil_SeCompletaSoloComoVendedor(string? rol)
    {
        using var context=new BunitContext();var api=Preparar(context,rol);var page=context.Render<MiPerfilAsesor>();
        Assert.Empty(page.FindAll("form"));Assert.Null(api.Token);Assert.Contains("cuenta de vendedor",page.Markup);
    }
    [Fact]
    public void Perfil_NoAnunciaExitoCuandoApiRechazaGuardado()
    {
        using var context=new BunitContext();var api=Preparar(context,"Vendedor");var page=context.Render<MiPerfilAsesor>();
        api.Estado=HttpStatusCode.Conflict;page.Find("form").Submit();
        page.WaitForAssertion(()=>Assert.Contains("No se pudo guardar",page.Markup));Assert.DoesNotContain("Perfil guardado",page.Markup);
    }
    [Fact]
    public void Perfil_ApiCaidaMuestraErrorSinFormularioVacio()
    {
        using var context=new BunitContext();Preparar(context,"Vendedor").Estado=HttpStatusCode.InternalServerError;
        var page=context.Render<MiPerfilAsesor>();Assert.Contains("No se pudo cargar tu perfil",page.Markup);Assert.Empty(page.FindAll("form"));
    }
}
