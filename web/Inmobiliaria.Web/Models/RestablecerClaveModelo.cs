using System.ComponentModel.DataAnnotations;
namespace Inmobiliaria.Web.Models;
public sealed class RestablecerClaveModelo
{
    [Required,MinLength(12),MaxLength(128)] public string Password {get;set;}="";
    [Required,Compare(nameof(Password),ErrorMessage="Las contraseñas no coinciden.")] public string Confirmacion {get;set;}="";
}
