using System.Net;
using System.Net.Http.Json;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Inmobiliaria.Data.Entities.DatabaseFirst;
using Microsoft.Extensions.DependencyInjection;
using Escenario = Inmobiliaria.IntegrationTests.DetallePublicacionHttpTests.Escenario;

namespace Inmobiliaria.IntegrationTests;

[Collection("Configuracion JWT")]
public sealed class CatalogoGestionHttpTests
{
    [Theory]
    [InlineData("buscar=Casa")][InlineData("buscar=Nagua")][InlineData("buscar=Centro")]
    [InlineData("tipo=1")][InlineData("provincia=1")][InlineData("moneda=DOP&precioMinimo=15000&precioMaximo=15000")]
    public async Task CoincidenciasIncluyenAnuncioYRespetanImportes(string query)
    {
        using var e = new Escenario(); using var c = e.App.CreateClient();
        var r = await c.GetFromJsonAsync<List<PublicacionResumenDto>>("/api/v1/publicaciones?" + query);
        var p = Assert.Single(r!); Assert.Equal(15, p.IdPublicacion); Assert.Equal(15000, p.Precio);
    }

    [Theory]
    [InlineData("buscar=inexistente")][InlineData("tipo=999")][InlineData("provincia=999")]
    [InlineData("moneda=USD")][InlineData("moneda=DOP&precioMinimo=15001")]
    [InlineData("moneda=DOP&precioMaximo=14999")][InlineData("pagina=2")]
    public async Task SinCoincidenciasDevuelveListaVacia(string query)
    {
        using var e = new Escenario(); using var c = e.App.CreateClient();
        Assert.Empty((await c.GetFromJsonAsync<List<PublicacionResumenDto>>("/api/v1/publicaciones?" + query))!);
    }

    [Theory]
    [InlineData("tipo=0")][InlineData("provincia=-1")][InlineData("moneda=EUR")][InlineData("pagina=0")]
    [InlineData("moneda=DOP&precioMinimo=-1")][InlineData("moneda=DOP&precioMinimo=1000000000")]
    [InlineData("moneda=DOP&precioMaximo=-1")][InlineData("moneda=DOP&precioMaximo=1000000000")]
    [InlineData("moneda=DOP&precioMinimo=20&precioMaximo=10")]
    [InlineData("precioMinimo=0")][InlineData("precioMaximo=10")]
    public async Task FiltroInvalidoEsBadRequest(string query)
    {
        using var e = new Escenario(); using var c = e.App.CreateClient();
        using var r = await c.GetAsync("/api/v1/publicaciones?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task RechazaBusquedaExcesivaYNormalizaEspacios()
    {
        using var e = new Escenario(); using var c = e.App.CreateClient();
        using var r = await c.GetAsync("/api/v1/publicaciones?buscar=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Single((await c.GetFromJsonAsync<List<PublicacionResumenDto>>("/api/v1/publicaciones?buscar=%20Nagua%20"))!);
    }

    [Fact]
    public async Task DuplicadoAnteriorNoApareceYConsultaPropiaIncluyeDepositoYMantenimiento()
    {
        using var e = new Escenario();
        e.Db.Publicaciones.Add(new Publicaciones { IdPublicacion = 16, IdPropiedad = 1, TipoOperacion = "Alquiler",
            Precio = 20000, Moneda = "DOP", Deposito = 40000, MantenimientoMensual = 1000, EstadoPublicacion = "Publicada" });
        await e.Db.SaveChangesAsync(); using var c = e.Cliente(1);
        Assert.Equal(16, Assert.Single((await c.GetFromJsonAsync<List<PublicacionResumenDto>>("/api/v1/publicaciones"))!).IdPublicacion);
        var propias = await c.GetFromJsonAsync<List<PublicacionGestionDto>>("/api/v1/publicaciones/mias");
        var actual = propias!.Single(p => p.IdPublicacion == 16);
        Assert.Equal(40000, actual.Deposito); Assert.Equal(1000, actual.MantenimientoMensual);
        using var scope = e.App.Services.CreateScope(); var repo = scope.ServiceProvider.GetRequiredService<IPropiedadRepository>();
        Assert.NotNull(await repo.BuscarPublicable(1, 1));
        Assert.Null(await repo.BuscarPublicable(2, 1));
    }
}
