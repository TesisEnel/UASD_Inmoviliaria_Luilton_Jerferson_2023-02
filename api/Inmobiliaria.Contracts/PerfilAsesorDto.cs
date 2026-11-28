using System.ComponentModel.DataAnnotations;

namespace Inmobiliaria.Contracts;

public sealed record AsesorPublicoDto(string Nombre, string? Presentacion, string? Telefono, string? Correo, string? FotoUrl)
{
    public string? FotoSubidaUrl { get; init; }
    public string TipoVendedor { get; init; } = "Particular";
}
public sealed record PerfilAsesorDto(string Nombre, string? Presentacion, string? Telefono, string? Correo, string? FotoUrl, bool Publicar)
{
    public bool TieneFotoSubida { get; init; }
    public string TipoVendedor { get; init; } = "Particular";
}

public sealed class PerfilAsesorRequest : IValidatableObject
{
    [Required, StringLength(150)] public string Nombre { get; set; } = "";
    [StringLength(300)] public string? Presentacion { get; set; }
    [StringLength(30)] public string? Telefono { get; set; }
    [StringLength(254)] public string? Correo { get; set; }
    [StringLength(1000)] public string? FotoUrl { get; set; }
    public bool Publicar { get; set; }
    [Required] public string TipoVendedor { get; set; } = "Particular";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TipoVendedor is not ("Particular" or "Agente" or "Inmobiliaria"))
            yield return new("Selecciona vendedor particular, agente o inmobiliaria.", [nameof(TipoVendedor)]);
        if (!string.IsNullOrWhiteSpace(Correo) && !new EmailAddressAttribute().IsValid(Correo.Trim()))
            yield return new("Escribe un correo de contacto válido.", [nameof(Correo)]);
        if (!string.IsNullOrWhiteSpace(FotoUrl) &&
            (!Uri.TryCreate(FotoUrl.Trim(), UriKind.Absolute, out var foto) || foto.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(foto.UserInfo)))
            yield return new("La foto debe ser un enlace HTTPS válido.", [nameof(FotoUrl)]);
        if (!string.IsNullOrWhiteSpace(Telefono))
        {
            var numero = new string(Telefono.Where(char.IsAsciiDigit).ToArray());
            if (numero.Length is < 8 or > 15 || Telefono.Any(c => !char.IsAsciiDigit(c) && !"+ ()-".Contains(c)))
                yield return new("Indica un teléfono válido con código de país, por ejemplo +18095551234.", [nameof(Telefono)]);
        }
    }
}
