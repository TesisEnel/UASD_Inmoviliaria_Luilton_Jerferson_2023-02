using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Models;
using Inmobiliaria.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.Web.Tests;

public sealed class CatalogoYEdicionTests
{
    private sealed class Respuestas : HttpMessageHandler
    {
        public int Cantidad { get; set; } = 1;
        public string? Fallo { get; set; }
        public bool Cancelar { get; set; }
        public bool Activa { get; set; }
        public int Consultas { get; private set; }
        public PublicacionRequest? Guardada { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var ruta = r.RequestUri!.AbsolutePath;
            if (Fallo == ruta)
            {
                if (Cancelar) throw new TaskCanceledException();
                throw new HttpRequestException("Error de conexión simulado.");
            }
            if (r.Method == HttpMethod.Post)
            {
                Guardada = await r.Content!.ReadFromJsonAsync<PublicacionRequest>(ct);
                return new(HttpStatusCode.Created) { Content = JsonContent.Create(new { id = 15 }) };
            }
            object datos;
            if (ruta == "/api/v1/publicaciones")
            {
                Consultas++;
                var cantidad = r.RequestUri.Query.Contains("pagina=2") ? 0 : Cantidad;
                datos = Enumerable.Range(1, cantidad).Select(i => new PublicacionResumen(i, "Casa " + i, "Nagua", "Centro", 2, 1, 25000, "DOP", 50000, 1000)).ToArray();
            }
            else datos = ruta switch
            {
                "/api/v1/catalogos/tipos" => new[] { new InmobiliariaApi.TipoDto(1, "Casa") },
                "/api/v1/catalogos/provincias" => new[] { new InmobiliariaApi.ProvinciaDto(1, "María Trinidad Sánchez") },
                "/api/v1/propiedades/1" => new PropiedadDto { IdPropiedad = 1, Titulo = "Casa propia" },
                "/api/v1/publicaciones/mias" => Activa ? new[] { new PublicacionGestionDto(15, 1, "Casa propia", "Publicada", 25000, "DOP") { Deposito = 50000, MantenimientoMensual = 1000 } } : Array.Empty<PublicacionGestionDto>(),
                _ when ruta.EndsWith("/imagenes") => Array.Empty<ImagenDto>(),
                _ => throw new InvalidOperationException("Ruta inesperada " + ruta)
            };
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(datos) };
        }
    }
    private static void Preparar(BunitContext c, Respuestas respuestas, string? rol = null)
    {
        var sesion = new SesionUsuario();
        if (rol is not null) sesion.Iniciar(new("token", DateTime.UtcNow.AddMinutes(30), new(1, "Ana", "Perez", rol)));
        c.Services.AddSingleton(sesion);
        c.Services.AddSingleton(new InmobiliariaApi(new HttpClient(respuestas) { BaseAddress = new Uri("http://localhost") }));
    }

    [Fact]
    public void CatalogoVacioDistingueAusenciaDeDatosYFiltrosSinCoincidencias()
    {
        using var c = new BunitContext(); var api = new Respuestas { Cantidad = 0 }; Preparar(c, api);
        var p = c.Render<Publicaciones>();
        p.WaitForAssertion(() => Assert.Contains("Todavía no hay propiedades", p.Markup));
        p.Find("#catalogo-buscar").Change("inexistente"); p.Find("form").Submit();
        p.WaitForAssertion(() => Assert.Contains("No encontramos alquileres", p.Markup));
        p.FindAll("button").Single(b => b.TextContent == "Limpiar filtros").Click();
        p.WaitForAssertion(() => Assert.Contains("Todavía no hay propiedades", p.Markup));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void ErrorDeCatalogoSeMuestraYSePuedeReintentar(bool cancelar)
    {
        using var c = new BunitContext(); var api = new Respuestas { Fallo = "/api/v1/publicaciones", Cancelar = cancelar }; Preparar(c, api);
        var p = c.Render<Publicaciones>();
        p.WaitForAssertion(() => Assert.NotEmpty(p.FindAll(".alert-danger")));
        api.Fallo = null; p.Find("form").Submit();
        p.WaitForAssertion(() => Assert.Single(p.FindAll(".property-card")));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void ErrorDeOpcionesConservaBusquedaPorTexto(bool cancelar)
    {
        using var c = new BunitContext(); var api = new Respuestas { Fallo = "/api/v1/catalogos/tipos", Cancelar = cancelar }; Preparar(c, api);
        var p = c.Render<Publicaciones>();
        p.WaitForAssertion(() => Assert.Contains("Puedes usar los demás filtros", p.Markup));
        Assert.Single(p.FindAll(".property-card"));
        p.Find("#catalogo-buscar").Change("Nagua"); p.Find("form").Submit();
        p.WaitForAssertion(() => Assert.Equal(2, api.Consultas));
    }

    [Fact]
    public void PaginaSiguienteVaciaMantieneLosResultadosYDesactivaSiguiente()
    {
        using var c = new BunitContext(); var api = new Respuestas { Cantidad = 20 }; Preparar(c, api);
        var p = c.Render<Publicaciones>();
        p.WaitForAssertion(() => Assert.Equal(20, p.FindAll(".property-card").Count));
        p.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();
        p.WaitForAssertion(() => Assert.Empty(p.FindAll(".catalog-pagination")));
        Assert.Equal(20, p.FindAll(".property-card").Count);
    }

    [Fact]
    public void RangoInvalidoNoConsultaYCambiarMonedaLimpiaImportes()
    {
        using var c = new BunitContext(); var api = new Respuestas(); Preparar(c, api);
        var p = c.Render<Publicaciones>();
        p.WaitForAssertion(() => Assert.Single(p.FindAll(".property-card")));
        p.Find("#catalogo-moneda").Change("DOP");
        p.Find("#catalogo-min").Change("20000"); p.Find("#catalogo-max").Change("10000");
        p.Find("form").Submit();
        Assert.Contains("El precio mínimo no puede superar", p.Find(".alert-danger").TextContent);
        Assert.Equal(1, api.Consultas);
        p.Find("#catalogo-moneda").Change("USD");
        Assert.True(string.IsNullOrEmpty(p.Find("#catalogo-min").GetAttribute("value")));
        p.Find("form").Submit(); p.WaitForAssertion(() => Assert.Equal(2, api.Consultas));
    }

    [Fact]
    public void EditarPublicacionCargaImportesActualesYGuardaSinCrearOtraPantalla()
    {
        using var c = new BunitContext(); var api = new Respuestas { Activa = true }; Preparar(c, api, "Vendedor");
        var p = c.Render<PublicarPropiedad>(x => x.Add(v => v.Id, 1));
        p.WaitForAssertion(() => Assert.Equal("Editar publicación", p.Find("h1").TextContent));
        Assert.Equal("50000", p.Find("#deposito").GetAttribute("value"));
        p.Find("#precio").Change("27000"); p.Find("form").Submit();
        p.WaitForAssertion(() => Assert.Contains("Publicación actualizada.", p.Find(".alert-success").TextContent));
        Assert.Equal(27000, api.Guardada!.Precio); Assert.Equal(50000, api.Guardada.Deposito);
    }
}
