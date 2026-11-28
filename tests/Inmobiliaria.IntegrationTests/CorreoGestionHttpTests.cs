using Inmobiliaria.Api.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Moq;
namespace Inmobiliaria.IntegrationTests;
public sealed class CorreoGestionHttpTests
{
    [Fact]
    public async Task Desarrollo_GuardaEnlaceEnCarpetaPrivadaSinEnviarCorreoReal()
    {
        var carpeta=Path.Combine(Path.GetTempPath(),"correo-test-"+Guid.NewGuid().ToString("N"));
        var entorno=new Mock<IWebHostEnvironment>();entorno.SetupGet(e=>e.EnvironmentName).Returns("Development");entorno.SetupGet(e=>e.ContentRootPath).Returns(carpeta);
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Web:UrlPublica"]="http://localhost:5175" }).Build();
        var correo=new CorreoRecuperacion(config,entorno.Object);
        try
        {
            Assert.True(correo.Disponible);await correo.Enviar("ana@example.test",new string('A',64));
            var archivo=Assert.Single(Directory.GetFiles(Path.Combine(carpeta,"App_Data","correos")));
            var texto=await File.ReadAllTextAsync(archivo);Assert.Contains("http://localhost:5175/restablecer-clave?correo=ana%40example.test&token=",texto);
        }
        finally{if(Directory.Exists(carpeta))Directory.Delete(carpeta,true);}
    }
    [Fact]
    public void Produccion_NoUsaBandejaLocalYExigeWebHttps()
    {
        var entorno=new Mock<IWebHostEnvironment>();entorno.SetupGet(e=>e.EnvironmentName).Returns("Production");
        var config=new ConfigurationBuilder().Build();Assert.False(new CorreoRecuperacion(config,entorno.Object).Disponible);
        var insegura=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {["Web:UrlPublica"]="http://no-segura.example.test",["Correo:Host"]="smtp.example.test",["Correo:Remitente"]="app@example.test"}).Build();
        Assert.False(new CorreoRecuperacion(insegura,entorno.Object).Disponible);
    }
}
