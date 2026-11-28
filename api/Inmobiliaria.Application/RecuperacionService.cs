using System.Security.Cryptography;
using System.Text;
using Inmobiliaria.Application.Persistencia;
namespace Inmobiliaria.Application;
public sealed class RecuperacionService(IRecuperacionRepository cuentas, IClavesCuenta claves, ICorreoRecuperacion correo)
{
    public bool Disponible => correo.Disponible;
    public async Task Solicitar(string direccion)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        if (await cuentas.Preparar(direccion.Trim().ToLowerInvariant(), Hash(token), DateTime.UtcNow.AddMinutes(30)))
            await correo.Enviar(direccion.Trim().ToLowerInvariant(), token);
    }
    public async Task<bool> Restablecer(string direccion, string token, string password)
    {
        if (password.Length is < 12 or > 128 || token.Length != 64 || !token.All(char.IsAsciiHexDigit)) return false;
        return await cuentas.Restablecer(direccion.Trim().ToLowerInvariant(), Hash(token), claves.Hashear(password), DateTime.UtcNow);
    }
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
