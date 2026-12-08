using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.Web.Tests;

public sealed class CoberturaPropiedadesTests
{
    private sealed class ApiPrueba : HttpMessageHandler
    {
        public string? Fallo { get; set; }
        public string? Mutacion { get; private set; }
        public string? Token { get; private set; }
        public int Consultas { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Token = request.Headers.Authorization?.Parameter;
            var ruta = request.RequestUri!.AbsolutePath;
            if (request.Method != HttpMethod.Get)
            {
                Mutacion = ruta;
                if (Fallo == "red-eliminar") throw new HttpRequestException("Red no disponible");
                if (Fallo == "timeout-eliminar") throw new TaskCanceledException();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }
            Consultas++;
            switch (Fallo)
            {
                case "red": throw new HttpRequestException("Red no disponible");
                case "timeout": throw new TaskCanceledException();
                case "json": return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("no es json") });
                case "permiso": return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
            }
            object datos = ruta switch
            {
                "/api/v1/propiedades" => new[] { new PropiedadDto { IdPropiedad = 1, Titulo = "Propiedad " + Token } },
                "/api/v1/propiedades/archivadas" => new[] { new PropiedadDto { IdPropiedad = 2, Titulo = "Propiedad archivada" } },
                "/api/v1/publicaciones/mias" => new[] { new PublicacionGestionDto(15, 1, "Anuncio pausado", "Pausada", 15000, "DOP") },
                _ => throw new InvalidOperationException(ruta)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(datos) });
        }
    }

    private static SesionUsuario Preparar(BunitContext context, ApiPrueba api, string? rol = "Vendedor")
    {
        var sesion = new SesionUsuario(); if (rol is not null) sesion.Iniciar(new("token-inicial", DateTime.UtcNow.AddMinutes(20), new(7, "Ana", "Perez", rol)));
        context.Services.AddSingleton(sesion);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api) { BaseAddress = new Uri("http://localhost") }));
        return sesion;
    }

    [Theory]
    [InlineData("red", "No se pudo conectar")]
    [InlineData("timeout", "tardó demasiado")]
    [InlineData("json", "formato inesperado")]
    [InlineData("permiso", "vendedor aprobada")]
    public void Listado_ErrorNoDejaCargaPermanenteYPermiteReintentar(string fallo, string mensaje)
    {
        using var context = new BunitContext(); var api = new ApiPrueba { Fallo = fallo }; Preparar(context, api);
        var pagina = context.Render<MisPropiedades>();
        pagina.WaitForAssertion(() => Assert.Contains(mensaje, pagina.Find("[role='alert']").TextContent));
        Assert.Empty(pagina.FindAll("tbody tr"));
        api.Fallo = null; pagina.FindAll("button").Single(b => b.TextContent == "Actualizar listado").Click();
        pagina.WaitForAssertion(() => Assert.Single(pagina.FindAll("tbody tr")));
        Assert.Empty(pagina.FindAll("[role='alert']"));
    }

    [Theory]
    [InlineData("red-eliminar", "No se pudo conectar")]
    [InlineData("timeout-eliminar", "tardó demasiado")]
    public void Eliminar_SinConfirmacionDeLaApiConservaLaFila(string fallo, string mensaje)
    {
        using var context = new BunitContext(); var api = new ApiPrueba { Fallo = fallo }; Preparar(context, api);
        var pagina = context.Render<MisPropiedades>(); pagina.WaitForAssertion(() => Assert.Single(pagina.FindAll("tbody tr")));
        pagina.Find("button[aria-label='Eliminar Propiedad token-inicial']").Click();
        pagina.WaitForAssertion(() => Assert.Contains(mensaje, pagina.Find("[role='alert']").TextContent));
        Assert.Single(pagina.FindAll("tbody tr")); Assert.DoesNotContain("Se eliminó del catálogo", pagina.Markup);
    }

    [Fact]
    public async Task CambioDeCuenta_RecargaConTokenNuevoYDisposeDesuscribeEventos()
    {
        using var context = new BunitContext(); var api = new ApiPrueba(); var sesion = Preparar(context, api);
        var pagina = context.Render<MisPropiedades>(); pagina.WaitForAssertion(() => Assert.Contains("Propiedad token-inicial", pagina.Markup));
        await pagina.InvokeAsync(() => sesion.Iniciar(new("token-nuevo", DateTime.UtcNow.AddMinutes(20), new(8, "Otra", "Cuenta", "Vendedor"))));
        pagina.WaitForAssertion(() => Assert.Contains("Propiedad token-nuevo", pagina.Markup));
        Assert.DoesNotContain("Propiedad token-inicial", pagina.Markup); Assert.Equal("token-nuevo", api.Token);
        await context.DisposeAsync(); var consultas = api.Consultas;
        sesion.Iniciar(new("tercer-token", DateTime.UtcNow.AddMinutes(20), new(9, "Tercera", "Cuenta", "Vendedor")));
        Assert.Equal(consultas, api.Consultas);
    }

    [Fact]
    public void Archivo_CancelarArchivadoNoEnviaUnaMutacion()
    {
        using var context = new BunitContext(); var api = new ApiPrueba(); Preparar(context, api);
        var pagina = context.Render<Archivo>(); pagina.FindAll("button").Single(b => b.TextContent == "Archivar propiedad").Click();
        Assert.Contains("Confirmar archivado", pagina.Markup); Assert.Null(api.Mutacion);
        pagina.FindAll("button").Single(b => b.TextContent == "Cancelar").Click();
        Assert.DoesNotContain("Confirmar archivado", pagina.Markup); Assert.Null(api.Mutacion);
    }

    [Theory]
    [InlineData("Confirmar archivado", "/api/v1/propiedades/1")]
    [InlineData("Restaurar propiedad", "/api/v1/propiedades/2/restaurar")]
    [InlineData("Volver a publicar", "/api/v1/publicaciones/15/reactivar")]
    public void Archivo_EnviaAccionSoloSobreElRegistroElegido(string boton, string ruta)
    {
        using var context = new BunitContext(); var api = new ApiPrueba(); Preparar(context, api);
        var pagina = context.Render<Archivo>();
        if (boton == "Confirmar archivado") pagina.FindAll("button").Single(b => b.TextContent == "Archivar propiedad").Click();
        pagina.FindAll("button").Single(b => b.TextContent == boton).Click();
        pagina.WaitForAssertion(() => Assert.Equal(ruta, api.Mutacion)); Assert.Equal("token-inicial", api.Token);
        Assert.Contains("Cambio guardado.", pagina.Markup);
    }

    [Theory]
    [InlineData(null)][InlineData("Comprador")][InlineData("Administrador")]
    public void Archivo_NoConsultaNiMuestraAccionesDeOtrosRoles(string? rol)
    {
        using var context = new BunitContext(); var api = new ApiPrueba(); Preparar(context, api, rol);
        var pagina = context.Render<Archivo>(); Assert.Empty(pagina.FindAll("button")); Assert.Equal(0, api.Consultas);
    }

    [Fact]
    public void Archivo_MuestraErrorDePermisoSinAnunciarExito()
    {
        using var context = new BunitContext(); var api = new ApiPrueba { Fallo = "permiso" }; Preparar(context, api);
        var pagina = context.Render<Archivo>(); Assert.Contains("No tienes permiso", pagina.Markup);
        Assert.DoesNotContain("Cambio guardado.", pagina.Markup);
    }
}
