using Inmobiliaria.Application;
using Inmobiliaria.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace Inmobiliaria.Api.Controllers;
[ApiController, Route("api/v1/auth"), EnableRateLimiting("recuperacion")]
public sealed class RecuperacionController(RecuperacionService recuperacion, ILogger<RecuperacionController> logger) : ControllerBase
{
    [HttpPost("olvide-clave")]
    public async Task<IActionResult> Solicitar(OlvideClaveRequest solicitud)
    {
        if (!recuperacion.Disponible) return Problem(statusCode:503,title:"La recuperación de contraseña no está disponible. Contacta con el administrador.");
        try { await recuperacion.Solicitar(solicitud.Correo); }
        catch (Exception ex) when (ex is System.Net.Mail.SmtpException or IOException or OperationCanceledException)
        { logger.LogWarning("No se pudo entregar el correo de recuperación."); }
        return Accepted(new { mensaje="Si existe una cuenta activa con ese correo, recibirás un enlace para cambiar tu contraseña." });
    }
    [HttpPost("restablecer-clave")]
    public async Task<IActionResult> Restablecer(RestablecerClaveRequest solicitud) =>
        await recuperacion.Restablecer(solicitud.Correo, solicitud.Token, solicitud.Password)
            ? Ok(new { mensaje="Contraseña actualizada. Inicia sesión con tu nueva contraseña." })
            : BadRequest(new { mensaje="El enlace no es válido o ha expirado. Solicita uno nuevo." });
}
