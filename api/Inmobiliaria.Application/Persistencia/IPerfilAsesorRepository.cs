using Inmobiliaria.Contracts;

namespace Inmobiliaria.Application.Persistencia;

public interface IPerfilAsesorRepository
{
    Task<PerfilAsesorDto?> Propio(int idUsuario);
    Task<string?> FotoPropia(int idUsuario);
    Task<bool> GuardarFoto(int idUsuario, string archivo);
    Task<bool> FotoVisible(int idVendedor, string archivo, DateTime ahora);
    Task<bool> GuardarPropio(int idUsuario, PerfilAsesorRequest perfil);
}
