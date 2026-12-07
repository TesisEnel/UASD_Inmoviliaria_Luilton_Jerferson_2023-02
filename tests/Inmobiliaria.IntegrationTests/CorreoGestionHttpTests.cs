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
    [Fact]
    public async Task Smtp_NoEntregaCredencialesCuandoServidorNoOfreceStartTls()
    {
        using var limite=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        listener.Start();
        var puerto=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        var servidor=Task.Run(async()=>
        {
            using var cliente=await listener.AcceptTcpClientAsync(limite.Token);
            await using var red=cliente.GetStream();
            using var reader=new StreamReader(red);
            await using var writer=new StreamWriter(red) {AutoFlush=true,NewLine="\r\n"};
            await writer.WriteLineAsync("220 localhost prueba SMTP");
            var saludo=await reader.ReadLineAsync(limite.Token);
            Assert.StartsWith("EHLO",saludo);
            await writer.WriteLineAsync("250 localhost");
            // Sin STARTTLS, la API debe detenerse antes de AUTH o MAIL FROM.
            var siguiente=await reader.ReadLineAsync(limite.Token);
            Assert.True(siguiente is null || siguiente.StartsWith("QUIT",StringComparison.Ordinal));
        });
        var entorno=new Mock<IWebHostEnvironment>();entorno.SetupGet(e=>e.EnvironmentName).Returns("Production");
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Web:UrlPublica"]="https://web.example.test",["Correo:Host"]="127.0.0.1",
            ["Correo:Puerto"]=puerto.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Correo:Remitente"]="app@example.test",["Correo:Usuario"]="usuario-prueba",["Correo:Password"]="credencial-ficticia"
        }).Build();
        var correo=new CorreoRecuperacion(config,entorno.Object);Assert.True(correo.Disponible);
        await Assert.ThrowsAsync<System.Net.Mail.SmtpException>(()=>correo.Enviar("ana@example.test",new string('A',64)));
        await servidor;
    }

}
