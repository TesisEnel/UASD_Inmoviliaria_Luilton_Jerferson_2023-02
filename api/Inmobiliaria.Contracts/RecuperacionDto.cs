using System.ComponentModel.DataAnnotations;
namespace Inmobiliaria.Contracts;
public sealed class OlvideClaveRequest
{
    [Required, EmailAddress, StringLength(254)] public string Correo { get; set; } = "";
}
public sealed class RestablecerClaveRequest
{
    [Required, EmailAddress, StringLength(254)] public string Correo { get; set; } = "";
    [Required, StringLength(128)] public string Token { get; set; } = "";
    [Required, MinLength(12), StringLength(128)] public string Password { get; set; } = "";
}
