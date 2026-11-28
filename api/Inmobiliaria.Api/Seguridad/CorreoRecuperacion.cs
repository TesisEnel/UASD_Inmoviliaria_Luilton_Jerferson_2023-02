using System.Net;
using System.Net.Mail;
using Inmobiliaria.Application.Persistencia;
namespace Inmobiliaria.Api.Seguridad;
public sealed class CorreoRecuperacion(IConfiguration config, IWebHostEnvironment entorno) : ICorreoRecuperacion
{
    private bool Smtp => !string.IsNullOrWhiteSpace(config["Correo:Host"]) && !string.IsNullOrWhiteSpace(config["Correo:Remitente"]);
    private string Web => config["Web:UrlPublica"] ?? "http://localhost:5175";
    public bool Disponible => Uri.TryCreate(Web,UriKind.Absolute,out var web)
        && (web.Scheme == "https" || (entorno.IsDevelopment() && web.Scheme=="http" && web.IsLoopback))
        && (Smtp || entorno.IsDevelopment());
    public async Task Enviar(string correo, string token)
    {
        if (!Disponible) throw new InvalidOperationException("Configura el correo de recuperación.");
        var link=$"{Web.TrimEnd('/')}/restablecer-clave?correo={Uri.EscapeDataString(correo)}&token={token}";
        using var mensaje=new MailMessage(config["Correo:Remitente"] ?? "desarrollo@inmobiliaria.test",correo)
        { Subject="Restablece tu contraseña de Inmobiliaria", Body=$"Abre este enlace para elegir una contraseña nueva. Caduca en 30 minutos y se puede usar una sola vez.\n\n{link}\n\nSi no lo solicitaste, ignora este mensaje.".Replace("\n",Environment.NewLine) };
        using var smtp=new SmtpClient();
        if (!Smtp)
        {
            var carpeta=config["Correo:CarpetaDesarrollo"] ?? Path.Combine(entorno.ContentRootPath,"App_Data","correos");
            Directory.CreateDirectory(carpeta);
            await File.WriteAllTextAsync(Path.Combine(carpeta,Guid.NewGuid().ToString("N")+".txt"),$"Para: {correo}{Environment.NewLine}{mensaje.Body}");
            return;
        }
        else
        {
            smtp.Host=config["Correo:Host"]!; smtp.Port=config.GetValue("Correo:Puerto",587); smtp.EnableSsl=true;
            smtp.Credentials=new NetworkCredential(config["Correo:Usuario"],config["Correo:Password"]);
        }
        using var plazo=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await smtp.SendMailAsync(mensaje,plazo.Token);
    }
}
