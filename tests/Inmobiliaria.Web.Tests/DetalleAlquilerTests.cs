using System.Net;
using System.Net.Http.Json;
using Bunit;
using Inmobiliaria.Contracts;
using Inmobiliaria.Web.Components;
using Inmobiliaria.Web.Components.Pages;
using Inmobiliaria.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.Web.Tests;

public sealed class DetalleAlquilerTests
{
    private sealed class ApiSimulada : HttpMessageHandler
    {
        public PublicacionDetalleDto Detalle { get; set; } = new(15, "Casa en Nagua", "Patio amplio", "Casa", "Nagua", "Centro", 3, 2, 1, 120, 15000, "DOP", 15000, 1000);
        public HttpStatusCode Estado { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode EstadoSolicitud { get; set; } = HttpStatusCode.Created;
        public bool SinFotos { get; set; }
        public bool ErrorFotos { get; set; }
        public SolicitudAlquilerRequest? Solicitud { get; private set; }
        public string? Token { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post)
            {
                Token = request.Headers.Authorization?.Parameter;
                Solicitud = await request.Content!.ReadFromJsonAsync<SolicitudAlquilerRequest>(cancellationToken);
                return new(EstadoSolicitud) { Content = JsonContent.Create(new { mensaje = "Ya existe una solicitud pendiente." }) };
            }
            if (request.RequestUri!.AbsolutePath.EndsWith("/imagenes"))
                return new(ErrorFotos ? HttpStatusCode.InternalServerError : HttpStatusCode.OK) { Content = JsonContent.Create(SinFotos ? Array.Empty<ImagenDto>() : new[] { new ImagenDto(1,"uno.jpg",0), new ImagenDto(2,"dos.jpg",1) }) };
            return new(Estado) { Content = JsonContent.Create(Detalle) };
        }
    }
    private static ApiSimulada Preparar(BunitContext context, string? rol = null)
    {
        var api = new ApiSimulada();
        var sesion = new SesionUsuario();
        if (rol is not null) sesion.Iniciar(new("token", DateTime.UtcNow.AddMinutes(30), new(7,"Ana","Perez",rol)));
        context.Services.AddSingleton(sesion);
        context.Services.AddSingleton(new InmobiliariaApi(new HttpClient(api) { BaseAddress = new Uri("http://localhost") }));
        return api;
    }
    [Fact]
    public void Detalle_MuestraCaracteristicasYTotalSinAlterarImportes()
    {
        using var context = new BunitContext();
        Preparar(context);
        var page = context.Render<DetallePublicacion>(p => p.Add(x => x.Id,15));
        Assert.Equal("Casa en Nagua",page.Find("h1").TextContent);
        Assert.Contains("Parqueos",page.Markup);
        Assert.Contains("120 m²",page.Find(".detail-features").TextContent);
        Assert.Contains(31000m.ToString("N2"),page.Find("[data-testid=total-inicial]").TextContent);
        Assert.NotNull(page.Find("a[href='/login']"));
        Assert.Empty(page.FindAll("textarea"));
    }
    [Theory]
    [InlineData(null,null,15000)]
    [InlineData(0,0,15000)]
    [InlineData(15000,null,30000)]
    [InlineData(null,1000,16000)]
    public void Detalle_DistingueImportesNoInformadosDeCero(int? deposito,int? mantenimiento,int total)
    {
        using var context = new BunitContext();
        var api=Preparar(context);
        api.Detalle=api.Detalle with { Deposito=deposito,MantenimientoMensual=mantenimiento };
        var page=context.Render<DetallePublicacion>(p=>p.Add(x=>x.Id,15));
        Assert.Contains(((decimal)total).ToString("N2"),page.Find("[data-testid=total-inicial]").TextContent);
        Assert.Equal(deposito is null || mantenimiento is null,page.Find(".rental-total").TextContent.Contains("Por confirmar"));
        Assert.Equal(deposito is null || mantenimiento is null,page.Markup.Contains("Subtotal"));
    }
    [Fact]
    public void Comprador_EnviaSolicitudYEvitaReenvioTrasExito()
    {
        using var context=new BunitContext(); var api=Preparar(context,"Comprador");
        var page=context.Render<DetallePublicacion>(p=>p.Add(x=>x.Id,15));
        page.Find("textarea").Change("Quiero visitarla");
        page.Find(".rental-sidebar button").Click();
        page.WaitForAssertion(()=>Assert.Contains("Solicitud enviada",page.Markup));
        Assert.Equal(new SolicitudAlquilerRequest(15,"Quiero visitarla"),api.Solicitud);
        Assert.Equal("token",api.Token);
        Assert.Empty(page.FindAll("textarea"));
        Assert.NotNull(page.Find("a[href='/mis-solicitudes']"));
    }
    [Fact]
    public void Solicitud_RechazadaConservaMensajeYPermiteCorregir()
    {
        using var context=new BunitContext(); var api=Preparar(context,"Comprador");
        api.EstadoSolicitud=HttpStatusCode.Conflict;
        var page=context.Render<DetallePublicacion>(p=>p.Add(x=>x.Id,15));
        page.Find(".rental-sidebar button").Click();
        page.WaitForAssertion(()=>Assert.Contains("Ya existe una solicitud pendiente",page.Markup));
        Assert.False(page.Find(".rental-sidebar button").HasAttribute("disabled"));
        Assert.NotNull(page.Find("textarea"));
    }
    [Theory]
    [InlineData(HttpStatusCode.NotFound,"Alquiler no disponible")]
    [InlineData(HttpStatusCode.InternalServerError,"No se pudo cargar la propiedad")]
    public void Detalle_ErrorNoMuestraFormulario(HttpStatusCode estado,string mensaje)
    {
        using var context=new BunitContext();Preparar(context,"Comprador").Estado=estado;
        var page=context.Render<DetallePublicacion>(p=>p.Add(x=>x.Id,15));
        Assert.Contains(mensaje,page.Markup);
        Assert.Empty(page.FindAll("textarea"));
    }
    [Fact]
    public void Vendedor_NoMuestraFormularioDeComprador()
    {
        using var context=new BunitContext();Preparar(context,"Vendedor");
        var page=context.Render<DetallePublicacion>(p=>p.Add(x=>x.Id,15));
        Assert.Contains("cuenta de comprador",page.Markup);
        Assert.Empty(page.FindAll("textarea"));
    }
    [Fact]
    public void Galeria_SeleccionaMiniaturaYAbreFotoCompleta()
    {
        using var context=new BunitContext();Preparar(context);
        var page=context.Render<GaleriaDetalle>(p=>p.Add(x=>x.Id,15).Add(x=>x.Titulo,"Casa"));
        page.Find("button[aria-label='Ver imagen 2']").Click();
        Assert.EndsWith("dos.jpg",page.Find(".detail-main-photo").GetAttribute("href"));
        Assert.Equal("true",page.Find("button[aria-label='Ver imagen 2']").GetAttribute("aria-pressed"));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Galeria_SinFotosOConErrorConservaDetalleDelAlquiler(bool error)
    {
        using var context=new BunitContext();var api=Preparar(context);
        api.SinFotos=true;api.ErrorFotos=error;
        var page=context.Render<DetallePublicacion>(p=>p.Add(x=>x.Id,15));
        Assert.NotNull(page.Find("[aria-label='Propiedad sin fotografías']"));
        Assert.Equal("Casa en Nagua",page.Find("h1").TextContent);
        Assert.Contains(31000m.ToString("N2"),page.Find("[data-testid=total-inicial]").TextContent);
    }
}
