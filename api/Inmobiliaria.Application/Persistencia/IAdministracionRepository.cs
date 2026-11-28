using Inmobiliaria.Contracts;
namespace Inmobiliaria.Application.Persistencia;
public interface IAdministracionRepository
{
    Task<bool> EsCompleto(int idUsuario);
    List<AdminTablaDto> Tablas();
    Task<AdminPaginaDto> Listar(string tabla,int pagina,string? buscar);
    Task<bool> Guardar(string tabla,AdminCambioRequest cambio,int idAdministrador);
    Task<bool> CrearAdministrador(string correo,string passwordHash,DateTime ahora);
}
