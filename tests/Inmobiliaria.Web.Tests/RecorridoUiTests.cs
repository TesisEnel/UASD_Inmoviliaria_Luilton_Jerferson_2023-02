using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Models;
using Inmobiliaria.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.Web.Tests;

public sealed class RecorridoUiTests
{
    private sealed class ApiSimulada : HttpMessageHandler
    {
        public bool ConGaleria { get; set; }
        public SolicitudAlquilerRequest? Solicitud { get; private set; }
        public PropiedadRequest? Propiedad { get; private set; }
        public PublicacionRequest? Publicacion { get; private set; }
        public string? Token { get; private set; }
        public string? UltimaMutacion { get; private set; }
        public string? ConsultaCatalogo { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Token = request.Headers.Authorization?.Parameter;
            var ruta = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Get && ruta == "/api/v1/publicaciones")
                ConsultaCatalogo = request.RequestUri.Query;
            if (request.Method == HttpMethod.Post)
            {
                UltimaMutacion=ruta;
                if (ruta.EndsWith("solicitudes")) Solicitud = await request.Content!.ReadFromJsonAsync<SolicitudAlquilerRequest>(cancellationToken);
                if (ruta.EndsWith("propiedades")) Propiedad = await request.Content!.ReadFromJsonAsync<PropiedadRequest>(cancellationToken);
                if (ruta.EndsWith("publicaciones")) Publicacion = await request.Content!.ReadFromJsonAsync<PublicacionRequest>(cancellationToken);
                return new(HttpStatusCode.Created) { Content = JsonContent.Create(new { id = 1 }) };
            }
            object datos = ruta switch
            {
                "/api/v1/solicitudes/1/contratos" => new[]{new ContratoDto(1,"ACA-PRUEBA",DateTime.UtcNow.AddDays(1),DateTime.UtcNow.AddDays(30),20000,"DOP","Borrador")},
                "/api/v1/solicitudes/1/pagos" => Array.Empty<PagoDto>(),
                "/api/v1/notificaciones" => new[]{new NotificacionDto(1,"Solicitud aceptada","Prueba","/mis-solicitudes",false,DateTime.UtcNow)},
                "/api/v1/publicaciones/15/imagenes" => ConGaleria ? new[] { new ImagenDto(1, "foto1.jpg", 0), new ImagenDto(2, "foto2.jpg", 1) } : Array.Empty<ImagenDto>(),
                "/api/v1/publicaciones" => new[] { new PublicacionResumen(15, "Casa de prueba", "Ciudad", "Sector", 2, 1, 15000, "DOP", null, null) },
                "/api/v1/publicaciones/mias" => Array.Empty<PublicacionGestionDto>(),
                "/api/v1/catalogos/tipos" => new[] { new InmobiliariaApi.TipoDto(1, "Casa") },
                "/api/v1/catalogos/provincias" => new[] { new InmobiliariaApi.ProvinciaDto(1, "Santo Domingo") },
                "/api/v1/propiedades/1" => new PropiedadDto { IdPropiedad = 1, Titulo = "Casa de prueba" },
                "/api/v1/propiedades" => Array.Empty<PropiedadDto>(),
                _ => throw new InvalidOperationException("Ruta no prevista: " + ruta)
            };
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(datos) };
        }
    }

    private static ApiSimulada Preparar(BunitContext context, string? rol)
    {
        var handler = new ApiSimulada();
        var sesion = new SesionUsuario();
        if (rol is not null) sesion.Iniciar(new("token-prueba", DateTime.UtcNow.AddMinutes(30), new(7, "Ana", "Perez", rol)));
        context.Services.AddSingleton(sesion);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost") }));
        return handler;
    }

    [Fact]
    public void Comprador_ConfirmaAcuerdoSoloTrasConfirmacionExplicita()
    {
        using var context=new BunitContext();var api=Preparar(context,"Comprador");
        var page=context.Render<ContratoSolicitud>(p=>p.Add(x=>x.Id,1));
        page.FindAll("button").Single(b=>b.TextContent=="Confirmar acuerdo académico").Click();
        Assert.Null(api.UltimaMutacion);
        Assert.Contains("No es una firma legal",page.Markup);
        page.FindAll("button").Single(b=>b.TextContent=="Confirmar operación").Click();
        page.WaitForAssertion(()=>Assert.Equal("/api/v1/solicitudes/1/contratos/activar",api.UltimaMutacion));
    }
    [Fact]
    public void Vendedor_NoPuedeConfirmarAcuerdoDelComprador()
    {
        using var context=new BunitContext();Preparar(context,"Vendedor");
        var page=context.Render<ContratoSolicitud>(p=>p.Add(x=>x.Id,1));
        Assert.DoesNotContain(page.FindAll("button"),b=>b.TextContent=="Confirmar acuerdo académico");
    }
    [Fact]
    public void Notificaciones_EnvianTokenAlMarcarLeida()
    {
        using var context=new BunitContext();var api=Preparar(context,"Comprador");
        var page=context.Render<Notificaciones>();page.FindAll("button").Single(b=>b.TextContent=="Marcar como leída").Click();
        page.WaitForAssertion(()=>Assert.Equal("/api/v1/notificaciones/1/leer",api.UltimaMutacion));Assert.Equal("token-prueba",api.Token);
    }
    [Fact]
    public void Galeria_PermiteRecorrerImagenes()
    {
        using var context = new BunitContext();
        Preparar(context, null).ConGaleria = true;
        var page = context.Render<Inmobiliaria.Web.Components.GaleriaPublicacion>(p => p.Add(x => x.Id, 15).Add(x => x.Titulo, "Casa"));
        Assert.EndsWith("foto1.jpg", page.Find("img").GetAttribute("src"));
        page.Find("button[aria-label='Imagen siguiente']").Click();
        Assert.EndsWith("foto2.jpg", page.Find("img").GetAttribute("src"));
        page.Find("button[aria-label='Imagen anterior']").Click();
        Assert.EndsWith("foto1.jpg", page.Find("img").GetAttribute("src"));
    }

    [Fact]
    public void Comprador_EnviaSolicitudDesdeCatalogo()
    {
        using var context = new BunitContext();
        var handler = Preparar(context, "Comprador");
        var page = context.Render<Publicaciones>();
        page.Find(".property-action").Click();
        page.Find("textarea").Change("Me interesa");
        page.FindAll("button").Single(b => b.TextContent == "Enviar solicitud").Click();
        page.WaitForAssertion(() => Assert.Contains("Solicitud enviada", page.Markup));
        Assert.Equal(new SolicitudAlquilerRequest(15, "Me interesa"), handler.Solicitud);
        Assert.Equal("token-prueba", handler.Token);
    }

    [Fact]
    public void Visitante_RecibeEnlaceDeLoginSinBotonDeSolicitud()
    {
        using var context = new BunitContext();
        Preparar(context, null);
        var page = context.Render<Publicaciones>();
        Assert.Empty(page.FindAll("button.property-action"));
        Assert.Equal("/login", page.Find("a[href='/login']").GetAttribute("href"));
    }

    [Fact]
    public void Catalogo_AplicaYLimpiarRestableceFiltros()
    {
        using var context = new BunitContext();
        var api = Preparar(context, null);
        var page = context.Render<Publicaciones>();
        page.Find("#catalogo-buscar").Change("Santo Domingo & Este");
        page.Find("#catalogo-tipo").Change("1");
        page.Find("#catalogo-provincia").Change("1");
        page.Find("#catalogo-moneda").Change("DOP");
        page.Find("#catalogo-max").Change("15000.50");
        page.Find("form.catalog-filters").Submit();
        page.WaitForAssertion(() =>
        {
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(api.ConsultaCatalogo);
            Assert.Equal("Santo Domingo & Este", query["buscar"].ToString());
            Assert.Equal("1", query["tipo"].ToString());
            Assert.Equal("1", query["provincia"].ToString());
            Assert.Equal("DOP", query["moneda"].ToString());
            Assert.Equal(15000.50m, decimal.Parse(query["precioMaximo"].ToString(),
                System.Globalization.CultureInfo.InvariantCulture));
        });
        page.Find(".catalog-filter-actions button[type=button]").Click();
        page.WaitForAssertion(() => Assert.Equal("", api.ConsultaCatalogo));
    }

    [Fact]
    public void Vendedor_CreaPropiedadDesdeFormulario()
    {
        using var context = new BunitContext();
        var handler = Preparar(context, "Vendedor");
        var page = context.Render<EditarPropiedad>();
        page.Find("#titulo").Change("Mi casa");
        page.Find("#descripcion").Change("Casa amplia");
        page.Find("#tipo").Change("1");
        page.Find("#provincia").Change("1");
        page.Find("#ciudad").Change("Santo Domingo");
        page.Find("#sector").Change("Centro");
        page.Find("#direccion").Change("Calle 1");
        page.Find("#metros").Change("80");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.NotNull(handler.Propiedad));
        Assert.Equal("Mi casa", handler.Propiedad!.Titulo);
        Assert.Equal(80, handler.Propiedad.MetrosCuadrados);
        Assert.EndsWith("/mis-propiedades", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Vendedor_PublicaAlquilerDesdeFormulario()
    {
        using var context = new BunitContext();
        var handler = Preparar(context, "Vendedor");
        var page = context.Render<PublicarPropiedad>(p => p.Add(x => x.Id, 1));
        page.Find("#precio").Change("15000");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Tu alquiler ya está publicado", page.Markup));
        Assert.Equal(new PublicacionRequest(1, "Alquiler", 15000, "DOP", null, null), handler.Publicacion);
    }
}
