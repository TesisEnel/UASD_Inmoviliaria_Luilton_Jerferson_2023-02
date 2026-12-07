using System.Net;
using System.Net.Http.Json;
using Inmobiliaria.Application;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Escenario = Inmobiliaria.IntegrationTests.DetallePublicacionHttpTests.Escenario;

namespace Inmobiliaria.IntegrationTests;

[Collection("Configuracion JWT")]
public sealed class RecuperacionGestionHttpTests
{
    [Theory]
    [InlineData("smtp")][InlineData("archivo")][InlineData("cancelada")]
    public async Task ErrorAlEnviarNoRevelaExistenciaDeCuenta(string tipo)
    {
        using var e = new Escenario();
        var correo = new Mock<ICorreoRecuperacion>(); correo.SetupGet(x => x.Disponible).Returns(true);
        Exception error = tipo switch { "smtp" => new System.Net.Mail.SmtpException("fallo simulado"), "archivo" => new IOException("fallo simulado"), _ => new OperationCanceledException() };
        correo.Setup(x => x.Enviar(It.IsAny<string>(), It.IsAny<string>())).ThrowsAsync(error);
        using var app = e.App.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton(correo.Object)));
        using var c = app.CreateClient();
        using var registrada = await c.PostAsJsonAsync("/api/v1/auth/olvide-clave", new OlvideClaveRequest { Correo = "privado@example.test" });
        using var desconocida = await c.PostAsJsonAsync("/api/v1/auth/olvide-clave", new OlvideClaveRequest { Correo = "nadie@example.test" });
        Assert.Equal(HttpStatusCode.Accepted, registrada.StatusCode);
        Assert.Equal(await registrada.Content.ReadAsStringAsync(), await desconocida.Content.ReadAsStringAsync());
        correo.Verify(x => x.Enviar("privado@example.test", It.IsAny<string>()), Times.Once);
    }

    [Theory]
    [InlineData(11, 64, 'A')][InlineData(129, 64, 'A')][InlineData(12, 63, 'A')][InlineData(12, 64, 'Z')]
    public async Task RestablecerRechazaTokensYClavesInvalidosSinPersistir(int largoClave, int largoToken, char letra)
    {
        var repo = new Mock<IRecuperacionRepository>(MockBehavior.Strict);
        var claves = new Mock<IClavesCuenta>(MockBehavior.Strict);
        var correo = new Mock<ICorreoRecuperacion>(MockBehavior.Strict);
        var servicio = new RecuperacionService(repo.Object, claves.Object, correo.Object);
        Assert.False(await servicio.Restablecer("ana@example.test", new string(letra, largoToken), new string('x', largoClave)));
        repo.VerifyNoOtherCalls(); claves.VerifyNoOtherCalls(); correo.VerifyNoOtherCalls();
    }
}
