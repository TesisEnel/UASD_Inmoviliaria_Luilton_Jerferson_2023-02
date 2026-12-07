using System.Net;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Inmobiliaria.Api.Seguridad;
using Microsoft.IdentityModel.Tokens;
using System.Net.Http.Json;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Inmobiliaria.Data.DatabaseFirst;
using Inmobiliaria.Data.Entities.DatabaseFirst;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Inmobiliaria.IntegrationTests;

[Collection("Configuracion JWT")]
public sealed class DetallePublicacionHttpTests
{
    internal sealed class Escenario : IDisposable
    {
        private readonly DbContextOptions<InmobiliariaDbFirstContext> opciones = new DbContextOptionsBuilder<InmobiliariaDbFirstContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        private readonly string secreto = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        public string CarpetaFotos { get; }=Path.Combine(Path.GetTempPath(),"asesores-test-"+Guid.NewGuid().ToString("N"));
        public CorreoPrueba Correo { get; }=new();
        public InmobiliariaDbFirstContext Db { get; }
        public WebApplicationFactory<Program> App { get; }
        public Escenario(string? conexionBlob = null, string? contenedorBlob = null)
        {
            Db = new(opciones);
            Db.Roles.Add(new Roles {IdRol=1,Nombre="Administrador"});
            Db.Roles.AddRange(new Roles { IdRol=2,Nombre="Vendedor" },new Roles { IdRol=3,Nombre="Comprador" });
            Db.Usuarios.Add(new() { IdUsuario=2,IdRol=2,Nombre="Otro",Apellido="Vendedor",Correo="otro@example.test",PasswordHash="no-publico",Telefono="8090000001",EstadoCuenta="Activa" });
            Db.Usuarios.Add(new() { IdUsuario=3,IdRol=3,Nombre="Comprador",Apellido="Prueba",Correo="comprador@example.test",PasswordHash="no-publico",Telefono="8090000002",EstadoCuenta="Activa" });
            Db.Usuarios.Add(new() { IdUsuario=4,IdRol=2,Nombre="Sin",Apellido="Perfil",Correo="sin@example.test",PasswordHash="no-publico",Telefono="8090000003",EstadoCuenta="Activa" });
            Db.Vendedores.Add(new() { IdVendedor=2,IdUsuario=2,Cedula="00000000001",TipoVendedor="Particular",CuentaAprobada=true,EstadoAprobacion="Aprobado",NombrePublico="Otro asesor" });
            Db.Usuarios.Add(new() { IdUsuario=1,IdRol=2,Nombre="Vendedor",Apellido="Prueba",Correo="privado@example.test",PasswordHash="no-publico",Telefono="8090000000",EstadoCuenta="Activa" });
            Db.Vendedores.Add(new() { IdVendedor=1,IdUsuario=1,Cedula="00000000000",TipoVendedor="Particular",CuentaAprobada=true,EstadoAprobacion="Aprobado" });
            Db.Usuarios.AddRange(new Usuarios {IdUsuario=5,IdRol=1,Nombre="Admin",Apellido="Prueba",Correo="admin@example.test",PasswordHash="no-publico",Telefono="",EstadoCuenta="Activa"},
                new Usuarios {IdUsuario=6,IdRol=1,Nombre="Moderador",Apellido="Prueba",Correo="moderador@example.test",PasswordHash="no-publico",Telefono="",EstadoCuenta="Activa"});
            Db.Administradores.AddRange(new Administradores {IdAdministrador=1,IdUsuario=5,NivelPermiso="Completo"},new Administradores {IdAdministrador=2,IdUsuario=6,NivelPermiso="Moderador"});
            Db.TiposPropiedad.Add(new() { IdTipoPropiedad=1,Nombre="Casa" });
            Db.Propiedades.Add(new() { IdPropiedad=1,IdVendedor=1,IdTipoPropiedad=1,IdProvincia=1,Titulo="Casa pública",Descripcion="Patio amplio",Ciudad="Nagua",Sector="Centro",Direccion="Dirección privada",Habitaciones=3,Banos=2,Parqueos=1,MetrosCuadrados=120,EstadoPropiedad="Disponible" });
            Db.Publicaciones.Add(new() { IdPublicacion=15,IdPropiedad=1,TipoOperacion="Alquiler",Precio=15000,Moneda="DOP",Deposito=15000,MantenimientoMensual=1000,EstadoPublicacion="Publicada" });
            Db.SaveChanges();
            App = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("Imagenes:CarpetaAsesores",CarpetaFotos);
                builder.UseSetting("Imagenes:Blob:Conexion",conexionBlob ?? "");
                builder.UseSetting("Imagenes:Blob:Endpoint","");
                builder.UseSetting("Imagenes:Blob:Contenedor",contenedorBlob ?? "propiedades");
                builder.UseSetting("Jwt:Issuer","pruebas-asesor");
                builder.UseSetting("Jwt:Audience","clientes-asesor");
                builder.UseSetting("ConnectionStrings:InmobiliariaConnection","Server=localhost;Database=NoSeUsa;Integrated Security=true;TrustServerCertificate=true");
                builder.ConfigureServices(services =>
                {
                    services.AddScoped(_ => new InmobiliariaDbFirstContext(opciones));
                    services.AddSingleton<ICorreoRecuperacion>(Correo);
                    services.AddSingleton(new ClaveJwt(secreto, desarrollo:true));
                });
            });
        }
        public HttpClient Cliente(int id)
        {
            var cliente=App.CreateClient();
            var jwt=new JwtSecurityToken("pruebas-asesor","clientes-asesor",[new Claim(ClaimTypes.NameIdentifier,id.ToString())],
                expires:DateTime.UtcNow.AddMinutes(10), signingCredentials:new SigningCredentials(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(secreto)),SecurityAlgorithms.HmacSha256));
            cliente.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",new JwtSecurityTokenHandler().WriteToken(jwt));
            return cliente;
        }
        public void Dispose() { App.Dispose(); Db.Dispose(); if(Directory.Exists(CarpetaFotos))Directory.Delete(CarpetaFotos,true); }
    }
    [Fact]
    public async Task Visitante_ObtieneDetalleRealSinDatosPrivados()
    {
        using var e=new Escenario(); using var cliente=e.App.CreateClient();
        using var respuesta=await cliente.GetAsync("/api/v1/publicaciones/15");
        Assert.Equal(HttpStatusCode.OK,respuesta.StatusCode);
        var detalle=await respuesta.Content.ReadFromJsonAsync<PublicacionDetalleDto>();
        Assert.NotNull(detalle);
        Assert.Equal(1,detalle.Parqueos);
        Assert.Equal(120,detalle.MetrosCuadrados);
        Assert.Equal("Patio amplio",detalle.Descripcion);
        var json=await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("privado@example.test",json);
        Assert.DoesNotContain("Dirección privada",json);
        Assert.DoesNotContain("no-publico",json);
        using var scope=e.App.Services.CreateScope();
        var repo=scope.ServiceProvider.GetRequiredService<IPropiedadRepository>();
        var catalogo=await repo.Catalogo("DOP",1,DateTime.UtcNow);
        Assert.Single(catalogo);
        Assert.Empty(await repo.Catalogo("USD",1,DateTime.UtcNow));
    }
    [Theory]
    [InlineData("archivada")]
    [InlineData("pausada")]
    [InlineData("alquilada")]
    [InlineData("vendedor-pendiente")]
    [InlineData("usuario-inactivo")]
    [InlineData("suspendido")]
    [InlineData("venta")]
    [InlineData("terreno")]
    public async Task PublicacionNoVisible_Devuelve404YSeOmiteDelCatalogo(string caso)
    {
        using var e=new Escenario();
        switch(caso)
        {
            case "archivada": e.Db.Propiedades.Single().EliminadoEn=DateTime.UtcNow; break;
            case "pausada": e.Db.Publicaciones.Single().EstadoPublicacion="Pausada"; break;
            case "alquilada": e.Db.Propiedades.Single().EstadoPropiedad="Alquilada"; break;
            case "vendedor-pendiente": e.Db.Vendedores.Single(v=>v.IdVendedor==1).CuentaAprobada=false; break;
            case "usuario-inactivo": e.Db.Usuarios.Single(u=>u.IdUsuario==1).EstadoCuenta="Inactiva"; break;
            case "suspendido": e.Db.Suspensiones.Add(new() { IdUsuario=1,IdAdministrador=1,Motivo="Prueba",Activa=true,FechaInicio=DateTime.UtcNow.AddDays(-1) }); break;
            case "venta": e.Db.Publicaciones.Single().TipoOperacion="Venta"; break;
            case "terreno": e.Db.TiposPropiedad.Single().Nombre="Terreno"; break;
        }
        await e.Db.SaveChangesAsync();
        using var cliente=e.App.CreateClient();
        using var respuesta=await cliente.GetAsync("/api/v1/publicaciones/15");
        Assert.Equal(HttpStatusCode.NotFound,respuesta.StatusCode);
        Assert.Empty((await cliente.GetFromJsonAsync<List<PublicacionResumenDto>>("/api/v1/publicaciones"))!);
    }
    [Fact]
    public async Task IdDesconocido_Devuelve404()
    {
        using var e=new Escenario(); using var cliente=e.App.CreateClient();
        using var respuesta=await cliente.GetAsync("/api/v1/publicaciones/999");
        Assert.Equal(HttpStatusCode.NotFound,respuesta.StatusCode);
    }

    internal sealed class CorreoPrueba : ICorreoRecuperacion
    {
        public bool Disponible {get;set;}=true;
        public string? Token {get;private set;}
        public string? Destino {get;private set;}
        public Task Enviar(string correo,string token){Destino=correo;Token=token;return Task.CompletedTask;}
    }
    private static PerfilAsesorRequest Perfil(bool publicar=true) => new()
    {
        Nombre="  Asesor de Nagua  ",Presentacion="  Alquileres en Nagua  ",Telefono="+1 (809) 555-1234",
        Correo="publico@example.test",FotoUrl="https://imagenes.example.test/asesor.jpg",Publicar=publicar
    };
    [Fact]
    public async Task Perfil_NecesitaSesionYRolVendedor()
    {
        using var e=new Escenario(); using var anonimo=e.App.CreateClient();using var comprador=e.Cliente(3);
        using var sinSesion=await anonimo.GetAsync("/api/v1/vendedor/perfil");
        using var sinRol=await comprador.PutAsJsonAsync("/api/v1/vendedor/perfil",Perfil());
        Assert.Equal(HttpStatusCode.Unauthorized,sinSesion.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,sinRol.StatusCode);
    }
    [Fact]
    public async Task PerfilPropio_NoCopiaContactosPrivadosPorDefecto()
    {
        using var e=new Escenario();using var cliente=e.Cliente(1);
        var perfil=await cliente.GetFromJsonAsync<PerfilAsesorDto>("/api/v1/vendedor/perfil");
        Assert.NotNull(perfil);Assert.Equal("Vendedor Prueba",perfil.Nombre);
        Assert.False(perfil.Publicar);Assert.Null(perfil.Correo);Assert.Null(perfil.Telefono);
        var detalle=await cliente.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");
        Assert.Null(detalle!.Asesor);
    }
    [Fact]
    public async Task GuardarPerfil_SoloModificaPropietarioYPermiteOcultarlo()
    {
        using var e=new Escenario();using var cliente=e.Cliente(1);
        using var guardado=await cliente.PutAsJsonAsync("/api/v1/vendedor/perfil",Perfil());
        Assert.Equal(HttpStatusCode.NoContent,guardado.StatusCode);
        var propio=await cliente.GetFromJsonAsync<PerfilAsesorDto>("/api/v1/vendedor/perfil");
        Assert.Equal("Asesor de Nagua",propio!.Nombre);
        var detalle=await cliente.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");
        Assert.Equal("publico@example.test",detalle!.Asesor!.Correo);
        Assert.Equal("Alquileres en Nagua",detalle.Asesor.Presentacion);
        using var scope=e.App.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<InmobiliariaDbFirstContext>();
        Assert.Equal("Otro asesor",(await db.Vendedores.FindAsync(2))!.NombrePublico);
        var usuario=await db.Usuarios.FindAsync(1);
        Assert.Equal("privado@example.test",usuario!.Correo);Assert.Equal("no-publico",usuario.PasswordHash);
        using var ocultado=await cliente.PutAsJsonAsync("/api/v1/vendedor/perfil",Perfil(false));
        Assert.Equal(HttpStatusCode.NoContent,ocultado.StatusCode);
        Assert.Null((await cliente.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15"))!.Asesor);
    }
    [Theory]
    [InlineData("foto")]
    [InlineData("correo")]
    [InlineData("telefono")]
    [InlineData("nombre")]
    public async Task PerfilInvalido_NoSeGuarda(string campo)
    {
        using var e=new Escenario();using var cliente=e.Cliente(1);var perfil=Perfil();
        switch(campo)
        {
            case "foto":perfil.FotoUrl="javascript:alert(1)";break;
            case "correo":perfil.Correo="no-es-correo";break;
            case "telefono":perfil.Telefono="abcd";break;
            case "nombre":perfil.Nombre=" ";break;
        }
        using var respuesta=await cliente.PutAsJsonAsync("/api/v1/vendedor/perfil",perfil);
        Assert.Equal(HttpStatusCode.BadRequest,respuesta.StatusCode);
        Assert.False((await cliente.GetFromJsonAsync<PerfilAsesorDto>("/api/v1/vendedor/perfil"))!.Publicar);
    }
    [Fact]
    public async Task PerfilSinContactos_PuedePublicarseSoloConNombre()
    {
        using var e=new Escenario();using var cliente=e.Cliente(1);
        using var respuesta=await cliente.PutAsJsonAsync("/api/v1/vendedor/perfil",new PerfilAsesorRequest { Nombre="Asesor",Publicar=true,Correo=" ",FotoUrl=" ",Telefono=" " });
        Assert.Equal(HttpStatusCode.NoContent,respuesta.StatusCode);
        var detalle=await cliente.GetFromJsonAsync<PublicacionDetalleDto>("/api/v1/publicaciones/15");
        Assert.NotNull(detalle!.Asesor);Assert.Null(detalle.Asesor.Correo);Assert.Null(detalle.Asesor.FotoUrl);Assert.Null(detalle.Asesor.Telefono);
    }
    [Fact]
    public async Task VendedorPendiente_PuedePrepararPerfilPeroPropiedadPermaneceOculta()
    {
        using var e=new Escenario();e.Db.Vendedores.Find(1)!.CuentaAprobada=false;await e.Db.SaveChangesAsync();
        using var cliente=e.Cliente(1);
        using var respuesta=await cliente.PutAsJsonAsync("/api/v1/vendedor/perfil",Perfil());
        Assert.Equal(HttpStatusCode.NoContent,respuesta.StatusCode);
        using var detalle=await cliente.GetAsync("/api/v1/publicaciones/15");
        Assert.Equal(HttpStatusCode.NotFound,detalle.StatusCode);
    }
    [Fact]
    public async Task CuentaSinRegistroDeVendedor_Devuelve404()
    {
        using var e=new Escenario();using var cliente=e.Cliente(4);
        using var get=await cliente.GetAsync("/api/v1/vendedor/perfil");
        using var put=await cliente.PutAsJsonAsync("/api/v1/vendedor/perfil",Perfil());
        Assert.Equal(HttpStatusCode.NotFound,get.StatusCode);Assert.Equal(HttpStatusCode.NotFound,put.StatusCode);
    }
}
