using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Inmobiliaria.Contracts;
using Inmobiliaria.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Escenario = Inmobiliaria.IntegrationTests.DetallePublicacionHttpTests.Escenario;

namespace Inmobiliaria.IntegrationTests;

[Collection("Configuracion JWT")]
public sealed class CoberturaGestionHttpTests
{
    private static JsonElement Json(object? value) => JsonSerializer.SerializeToElement(value);
    private static AdminCambioRequest Cambio(string clave, int id, string campo, object? valor) => new()
    {
        Claves = new() { [clave] = Json(id) },
        Valores = new() { [campo] = Json(valor) }
    };

    [Theory]
    [InlineData("Usuarios?pagina=0")]
    [InlineData("Usuarios?pagina=100001")]
    [InlineData("TablaInexistente")]
    public async Task Listado_InvalidoNoExponeDatos(string ruta)
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        using var respuesta = await admin.GetAsync("/api/v1/administracion/" + ruta);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(await e.Db.HistorialAcciones.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Listado_RechazaBusquedaDemasiadoLarga()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        using var respuesta = await admin.GetAsync("/api/v1/administracion/Usuarios?buscar=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("Propiedades", "IdPropiedad", "Precio", "-1")]
    [InlineData("Propiedades", "IdPropiedad", "Precio", "0")]
    [InlineData("Propiedades", "IdPropiedad", "MetrosCuadrados", "0")]
    [InlineData("Propiedades", "IdPropiedad", "MetrosCuadrados", "-10")]
    [InlineData("Propiedades", "IdPropiedad", "Titulo", "null")]
    [InlineData("Propiedades", "IdPropiedad", "Habitaciones", "\"tres\"")]
    [InlineData("Propiedades", "IdPropiedad", "IdProvincia", "0")]
    [InlineData("Propiedades", "IdPropiedad", "NoExiste", "1")]
    [InlineData("Vendedores", "IdVendedor", "CorreoPublico", "\"correo-invalido\"")]
    [InlineData("Vendedores", "IdVendedor", "EstadoAprobacion", "\"Inventado\"")]
    [InlineData("Roles", "IdRol", "Nombre", "\"Administrador falso\"")]
    [InlineData("Administradores", "IdAdministrador", "IdUsuario", "2")]
    public async Task Edicion_InvalidaNoPersisteNiCreaAuditoria(string tabla, string clave, string campo, string valorJson)
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        var cambio = new AdminCambioRequest { Claves = new() { [clave] = Json(1) }, Valores = new() { [campo] = JsonSerializer.Deserialize<JsonElement>(valorJson) } };
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/" + tabla, cambio);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(await e.Db.HistorialAcciones.AsNoTracking().ToListAsync());
        Assert.Equal("Casa pública", (await e.Db.Propiedades.AsNoTracking().SingleAsync()).Titulo);
    }

    [Fact]
    public async Task Edicion_RechazaTextoQueSuperaLaLongitudDelModelo()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/Vendedores", Cambio("IdVendedor", 1, "NombrePublico", new string('a', 151)));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Null((await e.Db.Vendedores.AsNoTracking().SingleAsync(v => v.IdVendedor == 1)).NombrePublico);
    }

    [Theory]
    [InlineData("sin-claves")]
    [InlineData("clave-incorrecta")]
    [InlineData("clave-extra")]
    [InlineData("sin-valores")]
    public async Task Edicion_RechazaIdentificacionIncompleta(string caso)
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        var cambio = Cambio("IdPropiedad", 1, "Titulo", "No debe guardarse");
        switch (caso)
        {
            case "sin-claves": cambio.Claves.Clear(); break;
            case "clave-incorrecta": cambio.Claves = new() { ["OtraClave"] = Json(1) }; break;
            case "clave-extra": cambio.Claves["OtraClave"] = Json(2); break;
            case "sin-valores": cambio.Valores.Clear(); break;
        }
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/Propiedades", cambio);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(await e.Db.HistorialAcciones.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Edicion_RegistroAusenteDevuelve404()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/Propiedades", Cambio("IdPropiedad", 9999, "Titulo", "No existe"));
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Administrador_NoPuedeQuitarseSuPermisoCompleto()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/Administradores", Cambio("IdAdministrador", 1, "NivelPermiso", "Soporte"));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("Completo", (await e.Db.Administradores.AsNoTracking().SingleAsync(a => a.IdUsuario == 5)).NivelPermiso);
    }

    [Fact]
    public async Task Edicion_ConservaDecimalesFechaBooleanoYNulosYAuditaSoloCampos()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        var fecha = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var cambio = Cambio("IdPublicacion", 15, "Precio", 17500.75m);
        cambio.Valores["FechaExpiracion"] = Json(fecha);
        cambio.Valores["Destacada"] = Json(true);
        cambio.Valores["Deposito"] = Json(null);
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/Publicaciones", cambio);
        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        var anuncio = await e.Db.Publicaciones.AsNoTracking().SingleAsync();
        Assert.Equal(17500.75m, anuncio.Precio); Assert.Equal(fecha, anuncio.FechaExpiracion); Assert.True(anuncio.Destacada); Assert.Null(anuncio.Deposito);
        var auditoria = Assert.Single(await e.Db.HistorialAcciones.AsNoTracking().ToListAsync());
        Assert.Equal(5, auditoria.IdUsuario); Assert.Contains("Precio", auditoria.Detalles); Assert.DoesNotContain("17500", auditoria.Detalles);
    }

    [Fact]
    public async Task BloquearOtraCuenta_InvalidaSuTokenAnterior()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5); using var vendedor = e.Cliente(1);
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/Usuarios", Cambio("IdUsuario", 1, "EstadoCuenta", "Bloqueada"));
        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        var cuenta = await e.Db.Usuarios.AsNoTracking().SingleAsync(u => u.IdUsuario == 1);
        Assert.Equal(1, cuenta.VersionSesion); Assert.NotNull(cuenta.ActualizadoEn);
        using var acceso = await vendedor.GetAsync("/api/v1/vendedor/perfil");
        Assert.Equal(HttpStatusCode.Unauthorized, acceso.StatusCode);
    }

    [Fact]
    public async Task Historial_SeConservaDeSoloLectura()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        using var primero = await admin.PutAsJsonAsync("/api/v1/administracion/Propiedades", Cambio("IdPropiedad", 1, "Titulo", "Cambio auditado"));
        Assert.Equal(HttpStatusCode.NoContent, primero.StatusCode);
        var auditoria = Assert.Single(await e.Db.HistorialAcciones.AsNoTracking().ToListAsync());
        using var respuesta = await admin.PutAsJsonAsync("/api/v1/administracion/HistorialAcciones", Cambio("IdAccion", auditoria.IdAccion, "Detalles", "Borrar huella"));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEqual("Borrar huella", (await e.Db.HistorialAcciones.AsNoTracking().SingleAsync()).Detalles);
    }

    [Fact]
    public async Task Paginacion_RespetaTotalOrdenYBusqueda()
    {
        using var e = new Escenario(); using var admin = e.Cliente(5);
        for (var id = 20; id < 44; id++)
            e.Db.TiposPropiedad.Add(new() { IdTipoPropiedad = id, Nombre = "Tipo prueba " + id });
        await e.Db.SaveChangesAsync();
        var pagina = await admin.GetFromJsonAsync<AdminPaginaDto>("/api/v1/administracion/TiposPropiedad?pagina=2");
        Assert.Equal(25, pagina!.Total); Assert.Equal(2, pagina.Pagina); Assert.Equal(5, pagina.Filas.Count);
        Assert.Equal(39, pagina.Filas[0]["IdTipoPropiedad"].GetInt32());
        var filtro = await admin.GetFromJsonAsync<AdminPaginaDto>("/api/v1/administracion/TiposPropiedad?buscar=Tipo%20prueba%2043");
        Assert.Single(filtro!.Filas); Assert.Equal(43, filtro.Filas[0]["IdTipoPropiedad"].GetInt32());
    }
    [Theory]
    [InlineData("correo-invalido", 20)]
    [InlineData("admin-nuevo@example.test", 15)]
    [InlineData("admin-nuevo@example.test", 129)]
    public async Task CrearAdmin_ValidaCredencialesAntesDeEscribir(string correo, int longitud)
    {
        using var e = new Escenario(); using var scope = e.App.Services.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<AdministracionService>();
        await Assert.ThrowsAsync<ArgumentException>(() => servicio.CrearAdministrador(correo, new string('X', longitud)));
        Assert.Equal(6, await e.Db.Usuarios.CountAsync());
    }

}
