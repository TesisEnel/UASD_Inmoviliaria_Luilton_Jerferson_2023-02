using System.Security.Claims;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
namespace Inmobiliaria.Application;
public sealed class AdministracionService(IAdministracionRepository datos,AccesoService acceso,IClavesCuenta claves)
{
    private async Task<int> Autorizar(ClaimsPrincipal principal)
    {
        var admin=await acceso.Administrador(principal);
        if(!await datos.EsCompleto(admin.IdUsuario))throw new AccesoDenegadoException("Se requiere un administrador con permiso Completo.");
        return admin.IdUsuario;
    }
    public async Task<List<AdminTablaDto>> Tablas(ClaimsPrincipal principal) { await Autorizar(principal);return datos.Tablas(); }
    public async Task<AdminPaginaDto> Listar(ClaimsPrincipal principal,string tabla,int pagina,string? buscar)
    {
        await Autorizar(principal);
        if(pagina is <1 or >100000 || buscar?.Length>100)throw new ArgumentException("Página o búsqueda no válida.");
        return await datos.Listar(tabla,pagina,buscar);
    }
    public async Task<bool> Guardar(ClaimsPrincipal principal,string tabla,AdminCambioRequest cambio) =>
        await datos.Guardar(tabla,cambio,await Autorizar(principal));
    // Solo se invoca desde la consola del servidor; no se expone como registro público.
    public Task<bool> CrearAdministrador(string correo,string password)
    {
        if(!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo) || password.Length is <16 or >128)
            throw new ArgumentException("Indica un correo válido y una contraseña de 16 a 128 caracteres.");
        return datos.CrearAdministrador(correo.Trim().ToLowerInvariant(),claves.Hashear(password),DateTime.UtcNow);
    }
}
