using Inmobiliaria.Application.Persistencia;
using Microsoft.EntityFrameworkCore;
namespace Inmobiliaria.Data.Persistencia;
internal sealed class RecuperacionRepository(ContextoDatos db) : IRecuperacionRepository
{
    public async Task<bool> Preparar(string correo, string hash, DateTime expira)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == correo && u.EstadoCuenta == "Activa");
        if (usuario is null) return false;
        usuario.RecuperacionHash = hash; usuario.RecuperacionExpiraEn = expira;
        try { await db.SaveChangesAsync(); return true; }
        catch (DbUpdateConcurrencyException) { return false; }
    }
    public async Task<bool> Restablecer(string correo, string hash, string passwordHash, DateTime ahora)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == correo && u.EstadoCuenta == "Activa"
            && u.RecuperacionHash == hash && u.RecuperacionExpiraEn > ahora);
        if (usuario is null) return false;
        usuario.PasswordHash = passwordHash; usuario.RecuperacionHash = null; usuario.RecuperacionExpiraEn = null;
        usuario.VersionSesion++; usuario.ActualizadoEn = ahora;
        try { await db.SaveChangesAsync(); return true; }
        catch (DbUpdateConcurrencyException) { return false; }
    }
}
