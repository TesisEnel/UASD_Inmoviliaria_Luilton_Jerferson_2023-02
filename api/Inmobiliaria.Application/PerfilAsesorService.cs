using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;

namespace Inmobiliaria.Application;

public sealed class PerfilAsesorService(IPerfilAsesorRepository perfiles, AccesoService acceso)
{
    private async Task<int> Vendedor(ClaimsPrincipal principal)
    {
        var usuario = await acceso.Usuario(principal);
        if (usuario.Rol != "Vendedor") throw new AccesoDenegadoException();
        return usuario.IdUsuario;
    }
    public async Task<PerfilAsesorDto?> Propio(ClaimsPrincipal principal) => await perfiles.Propio(await Vendedor(principal));

    public async Task<bool> Guardar(ClaimsPrincipal principal, PerfilAsesorRequest perfil)
    {
        var id = await Vendedor(principal);
        var errores = new List<ValidationResult>();
        if (!Validator.TryValidateObject(perfil, new ValidationContext(perfil), errores, true))
            throw new ArgumentException(errores[0].ErrorMessage);
        var normalizado = new PerfilAsesorRequest
        {
            Nombre = perfil.Nombre.Trim(), Presentacion = Limpiar(perfil.Presentacion),
            Telefono = Limpiar(perfil.Telefono), Correo = Limpiar(perfil.Correo),
            FotoUrl = Limpiar(perfil.FotoUrl), Publicar = perfil.Publicar, TipoVendedor = perfil.TipoVendedor
        };
        return await perfiles.GuardarPropio(id, normalizado);
    }
    public async Task<string?> Foto(ClaimsPrincipal principal) => await perfiles.FotoPropia(await Vendedor(principal));
    public async Task<bool> GuardarFoto(ClaimsPrincipal principal, string archivo) => await perfiles.GuardarFoto(await Vendedor(principal), archivo);
    private static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
