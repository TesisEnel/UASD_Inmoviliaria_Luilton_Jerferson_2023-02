using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components.Layout;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
namespace Inmobiliaria.Web.Tests;
public sealed class NavegacionSesionTests
{
    private static SesionUsuario Preparar(BunitContext context,string? rol)
    {
        var sesion=new SesionUsuario();if(rol is not null)sesion.Iniciar(Respuesta(rol));
        context.Services.AddSingleton(sesion);return sesion;
    }
    private static LoginResponse Respuesta(string rol)=>new("token-prueba",DateTime.UtcNow.AddMinutes(30),new(7,"Ana","Perez",rol));
    [Theory]
    [InlineData(null,"/login")]
    [InlineData("Comprador","/mis-solicitudes")]
    [InlineData("Vendedor","/mi-perfil-asesor")]
    [InlineData("Administrador","/administracion")]
    public void Menu_MuestraAccionesCorrespondientesAlRol(string? rol,string enlace)
    {
        using var context=new BunitContext();Preparar(context,rol);var menu=context.Render<NavMenu>();
        Assert.NotNull(menu.Find($"a[href='{enlace}']"));
        Assert.Equal(rol=="Administrador",menu.FindAll("a[href='/administracion']").Count==1);
        Assert.Equal(rol=="Vendedor",menu.FindAll("a[href='/mi-perfil-asesor']").Count==1);
        Assert.Equal(rol is "Comprador" or "Vendedor",menu.FindAll("a[href='/mis-solicitudes']").Count==1);
        menu.Find(".menu-toggle").Click();Assert.Equal("true",menu.Find(".menu-toggle").GetAttribute("aria-expanded"));
        menu.Find("a[href='/publicaciones']").Click();Assert.Equal("false",menu.Find(".menu-toggle").GetAttribute("aria-expanded"));
    }
    [Fact]
    public async Task Menu_CambioDeSesionActualizaOpcionesYSalirCierraSesion()
    {
        using var context=new BunitContext();var sesion=Preparar(context,null);var menu=context.Render<NavMenu>();
        await menu.InvokeAsync(()=>sesion.Iniciar(Respuesta("Vendedor")));
        menu.WaitForAssertion(()=>Assert.NotNull(menu.Find("a[href='/mi-perfil-asesor']")));
        menu.FindAll("button").Single(b=>b.TextContent=="Salir").Click();
        Assert.False(sesion.EstaAutenticado);Assert.Empty(menu.FindAll("a[href='/mi-perfil-asesor']"));
        Assert.EndsWith("/",context.Services.GetRequiredService<NavigationManager>().Uri);
        menu.Dispose();sesion.Iniciar(Respuesta("Comprador"));
    }
    private sealed class LoginApi(string? rol,HttpStatusCode estado=HttpStatusCode.OK) : HttpMessageHandler
    {
        public LoginRequest? Solicitud {get;private set;}
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            Solicitud=await request.Content!.ReadFromJsonAsync<LoginRequest>(cancellationToken);
            return new(estado) {Content=JsonContent.Create(rol is null?null:Respuesta(rol))};
        }
    }
    [Theory]
    [InlineData("Comprador","/publicaciones")]
    [InlineData("Vendedor","/mis-propiedades")]
    [InlineData("Administrador","/administracion")]
    public void Login_RedireccionaCadaRolASuPantalla(string rol,string destino)
    {
        using var context=new BunitContext();var sesion=Preparar(context,null);using var api=new LoginApi(rol);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api) {BaseAddress=new Uri("http://localhost")}));
        var page=context.Render<Login>();page.FindAll("input")[0].Change("ana@example.test");page.FindAll("input")[1].Change("Password-valido-2026!");page.Find("form").Submit();
        page.WaitForAssertion(()=>Assert.True(sesion.EstaAutenticado));Assert.Equal(rol,sesion.Usuario!.Rol);
        Assert.EndsWith(destino,context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Equal("ana@example.test",api.Solicitud!.Correo);
    }
    [Fact]
    public void Login_CredencialesIncorrectasNoIniciaSesion()
    {
        using var context=new BunitContext();var sesion=Preparar(context,null);using var api=new LoginApi(null,HttpStatusCode.Unauthorized);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api) {BaseAddress=new Uri("http://localhost")}));
        var page=context.Render<Login>();page.FindAll("input")[0].Change("ana@example.test");page.FindAll("input")[1].Change("Password-incorrecto!");page.Find("form").Submit();
        page.WaitForAssertion(()=>Assert.Contains("Correo o contraseña incorrectos",page.Markup));Assert.False(sesion.EstaAutenticado);
        Assert.NotNull(page.Find("a[href='/olvide-clave']"));
    }
}
