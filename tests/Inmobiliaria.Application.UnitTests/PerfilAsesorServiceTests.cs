using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Moq;

namespace Inmobiliaria.Application.UnitTests;

public sealed class PerfilAsesorServiceTests
{
    [Fact]
    public async Task Guardar_NormalizaCamposYUsaIdentidadAutenticada()
    {
        var e=new Escenario();var perfiles=new Mock<IPerfilAsesorRepository>();
        perfiles.Setup(p=>p.GuardarPropio(7,It.IsAny<PerfilAsesorRequest>())).ReturnsAsync(true);
        var servicio=new PerfilAsesorService(perfiles.Object,e.Acceso);
        Assert.True(await servicio.Guardar(e.Principal,new PerfilAsesorRequest {Nombre="  Ana  ",Presentacion=" ",Correo=" contacto@example.test ",Telefono=" +18095551234 ",FotoUrl=" https://images.example.test/a.jpg ",Publicar=true}));
        perfiles.Verify(p=>p.GuardarPropio(7,It.Is<PerfilAsesorRequest>(x=>x.Nombre=="Ana" && x.Presentacion==null && x.Correo=="contacto@example.test" && x.Telefono=="+18095551234" && x.FotoUrl=="https://images.example.test/a.jpg" && x.Publicar)),Times.Once);
    }
    [Fact]
    public async Task Guardar_ValidacionTambienProtegeLlamadasFueraDelControlador()
    {
        var e=new Escenario();var perfiles=new Mock<IPerfilAsesorRepository>();var servicio=new PerfilAsesorService(perfiles.Object,e.Acceso);
        await Assert.ThrowsAsync<ArgumentException>(()=>servicio.Guardar(e.Principal,new PerfilAsesorRequest {Nombre="Ana",FotoUrl="http://inseguro.example.test/a.jpg"}));
        perfiles.VerifyNoOtherCalls();
    }
    [Fact]
    public async Task Comprador_NoPuedeLeerNiGuardarPerfilDeAsesor()
    {
        var e=new Escenario("Comprador");var perfiles=new Mock<IPerfilAsesorRepository>();var servicio=new PerfilAsesorService(perfiles.Object,e.Acceso);
        await Assert.ThrowsAsync<AccesoDenegadoException>(()=>servicio.Propio(e.Principal));
        await Assert.ThrowsAsync<AccesoDenegadoException>(()=>servicio.Guardar(e.Principal,new PerfilAsesorRequest {Nombre="Ana"}));
        perfiles.VerifyNoOtherCalls();
    }
}
