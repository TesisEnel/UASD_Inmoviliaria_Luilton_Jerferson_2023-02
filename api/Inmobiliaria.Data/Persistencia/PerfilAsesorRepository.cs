using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inmobiliaria.Data.Persistencia;

internal sealed class PerfilAsesorRepository(ContextoDatos db) : IPerfilAsesorRepository
{
    public Task<PerfilAsesorDto?> Propio(int idUsuario) => (
        from vendedor in db.Vendedores.AsNoTracking()
        join usuario in db.Usuarios on vendedor.IdUsuario equals usuario.IdUsuario
        where vendedor.IdUsuario == idUsuario
        select new PerfilAsesorDto(vendedor.NombrePublico ?? usuario.Nombre + " " + usuario.Apellido,
            vendedor.PresentacionPublica, vendedor.TelefonoPublico, vendedor.CorreoPublico,
            vendedor.FotoPublicaUrl, vendedor.PerfilPublico) { TieneFotoSubida = vendedor.FotoArchivo != null, TipoVendedor = vendedor.TipoVendedor }).SingleOrDefaultAsync();

    public async Task<bool> GuardarPropio(int idUsuario, PerfilAsesorRequest perfil)
    {
        var vendedor = await db.Vendedores.SingleOrDefaultAsync(v => v.IdUsuario == idUsuario);
        if (vendedor is null) return false;
        vendedor.NombrePublico = perfil.Nombre;
        vendedor.PresentacionPublica = perfil.Presentacion;
        vendedor.TelefonoPublico = perfil.Telefono;
        vendedor.CorreoPublico = perfil.Correo;
        vendedor.FotoPublicaUrl = perfil.FotoUrl;
        vendedor.PerfilPublico = perfil.Publicar;
        vendedor.TipoVendedor = perfil.TipoVendedor;
        await db.SaveChangesAsync();
        return true;
    }
    public Task<string?> FotoPropia(int idUsuario) => db.Vendedores.Where(v=>v.IdUsuario==idUsuario).Select(v=>v.FotoArchivo).SingleOrDefaultAsync();
    public async Task<bool> GuardarFoto(int idUsuario, string archivo)
    {
        var vendedor=await db.Vendedores.SingleOrDefaultAsync(v=>v.IdUsuario==idUsuario);
        if(vendedor is null) return false;
        vendedor.FotoArchivo=archivo; await db.SaveChangesAsync(); return true;
    }
    public Task<bool> FotoVisible(int idVendedor,string archivo,DateTime ahora) => (
        from v in db.Vendedores join u in db.Usuarios on v.IdUsuario equals u.IdUsuario
        where v.IdVendedor==idVendedor && v.FotoArchivo==archivo && v.PerfilPublico && v.CuentaAprobada
            && v.EstadoAprobacion=="Aprobado" && u.EstadoCuenta=="Activa"
            && !db.Suspensiones.Any(s=>s.IdUsuario==u.IdUsuario && s.Activa && s.FechaInicio<=ahora && (s.FechaFin==null || s.FechaFin>ahora))
        select v.IdVendedor).AnyAsync();
}
