namespace Inmobiliaria.Application.Persistencia;
public interface IRecuperacionRepository
{
    Task<bool> Preparar(string correo, string hash, DateTime expira);
    Task<bool> Restablecer(string correo, string hash, string passwordHash, DateTime ahora);
}
public interface ICorreoRecuperacion
{
    bool Disponible { get; }
    Task Enviar(string correo, string token);
}
