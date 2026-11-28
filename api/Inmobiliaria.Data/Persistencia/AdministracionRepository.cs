using System.Linq.Expressions;
using System.Text.Json;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
#if DATABASE_FIRST_GENERATED
using Inmobiliaria.Data.Entities.DatabaseFirst;
#else
using Inmobiliaria.Data.Entities;
#endif
namespace Inmobiliaria.Data.Persistencia;
internal sealed class AdministracionRepository(ContextoDatos db) : IAdministracionRepository
{
    private static readonly HashSet<string> Secretos = ["PasswordHash","RecuperacionHash","RecuperacionExpiraEn","VersionSesion"];
    private static readonly HashSet<string> Internos = ["FotoArchivo","UrlImagen"];
    private static readonly Dictionary<string,string[]> Estados = new()
    {
        ["EstadoCuenta"]=["Activa","Pendiente","Suspendida","Bloqueada","Cerrada"],
        ["EstadoPropiedad"]=["Disponible","Ocupada","Vendida","Alquilada","Mantenimiento"],
        ["EstadoPublicacion"]=["Borrador","Pendiente","Publicada","Pausada","Rechazada","Finalizada"],
        ["EstadoAprobacion"]=["Pendiente","Aprobado","Rechazado"],
        ["TipoVendedor"]=["Particular","Inmobiliaria","Agente"],
        ["TipoOperacion"]=["Alquiler"], ["Moneda"]=["DOP","USD"],
        ["NivelPermiso"]=["Completo","Moderador","Soporte"]
    };
    private IEnumerable<IEntityType> Entidades => db.Model.GetEntityTypes().Where(t=>t.GetViewName()==null && t.FindPrimaryKey()!=null && t.GetTableName()!=null);
    private IEntityType Entidad(string nombre) => Entidades.SingleOrDefault(t=>string.Equals(t.GetTableName(),nombre,StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException("Tabla no disponible.");
    public Task<bool> EsCompleto(int idUsuario)=>db.Administradores.AnyAsync(a=>a.IdUsuario==idUsuario && a.NivelPermiso=="Completo");
    private static bool Editable(IEntityType tipo,IProperty p)=>!p.IsPrimaryKey() && !Secretos.Contains(p.Name) && !Internos.Contains(p.Name)
        && tipo.ClrType.Name is not ("HistorialAcciones" or "HistorialAprobaciones")
        && !(tipo.ClrType.Name=="Usuarios" && p.Name=="IdRol")
        && !(tipo.ClrType.Name=="Administradores" && p.Name=="IdUsuario")
        && !(tipo.ClrType.Name=="Roles" && p.Name=="Nombre");
    private static string Tipo(IProperty p)
    {
        var t=Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
        return t==typeof(bool)?"booleano":t==typeof(DateTime)?"fecha":t==typeof(int)?"entero":t==typeof(decimal)||t==typeof(double)?"decimal":"texto";
    }
    public List<AdminTablaDto> Tablas()=>Entidades.OrderBy(t=>t.GetTableName()).Select(t=>new AdminTablaDto(t.GetTableName()!,
        t.GetProperties().Where(p=>!Secretos.Contains(p.Name)).Select(p=>new AdminColumnaDto(p.Name,Tipo(p),Editable(t,p),!p.IsNullable,p.GetMaxLength(),p.IsPrimaryKey())).ToList())).ToList();
    public Task<AdminPaginaDto> Listar(string tabla,int pagina,string? buscar)
    {
        var tipo=Entidad(tabla);
        return (Task<AdminPaginaDto>)typeof(AdministracionRepository).GetMethod(nameof(ListarTipo))!
            .MakeGenericMethod(tipo.ClrType).Invoke(this,[tipo,pagina,buscar])!;
    }
    public async Task<AdminPaginaDto> ListarTipo<T>(IEntityType tipo,int pagina,string? buscar) where T:class
    {
        IQueryable<T> consulta=db.Set<T>().AsNoTracking();
        if(!string.IsNullOrWhiteSpace(buscar))
        {
            var parametro=Expression.Parameter(typeof(T),"fila");Expression? filtro=null;
            foreach(var p in tipo.GetProperties().Where(p=>p.ClrType==typeof(string) && !Secretos.Contains(p.Name)))
            {
                var campo=Expression.Property(parametro,p.Name);
                var condicion=Expression.AndAlso(Expression.NotEqual(campo,Expression.Constant(null,typeof(string))),
                    Expression.Call(campo,nameof(string.Contains),Type.EmptyTypes,Expression.Constant(buscar.Trim())));
                filtro=filtro is null?condicion:Expression.OrElse(filtro,condicion);
            }
            if(filtro is not null)consulta=consulta.Where(Expression.Lambda<Func<T,bool>>(filtro,parametro));
        }
        var claves=tipo.FindPrimaryKey()!.Properties;var total=await consulta.CountAsync();
        var ordenada=consulta.OrderBy(e=>EF.Property<int>(e,claves[0].Name));
        foreach(var clave in claves.Skip(1))ordenada=ordenada.ThenBy(e=>EF.Property<int>(e,clave.Name));
        var filas=await ordenada.Skip((pagina-1)*20).Take(20).ToListAsync();
        var campos=tipo.GetProperties().Where(p=>!Secretos.Contains(p.Name)).ToList();
        return new(tipo.GetTableName()!,pagina,total,filas.Select(e=>campos.ToDictionary(p=>p.Name,
            p=>JsonSerializer.SerializeToElement(p.PropertyInfo!.GetValue(e),p.ClrType))).ToList());
    }
    public async Task<bool> Guardar(string tabla,AdminCambioRequest cambio,int idAdministrador)
    {
        var tipo=Entidad(tabla);var claves=tipo.FindPrimaryKey()!.Properties;
        if(cambio.Claves.Count!=claves.Count || cambio.Valores.Count==0 || cambio.Valores.Count>100)throw new ArgumentException("Indica las claves y los campos a modificar.");
        var valoresClave=claves.Select(p=>cambio.Claves.TryGetValue(p.Name,out var valor)?Convertir(p,valor):throw new ArgumentException("Falta una clave.")).ToArray();
        var entidad=await db.FindAsync(tipo.ClrType,valoresClave);if(entidad is null)return false;
        var entry=db.Entry(entidad);
        foreach(var (nombre,valor) in cambio.Valores)
        {
            var p=tipo.FindProperty(nombre);
            if(p is null || !Editable(tipo,p))throw new ArgumentException($"El campo {nombre} no se puede editar aquí.");
            var nuevo=Convertir(p,valor);
            if(entidad is Usuarios usuario && usuario.IdUsuario==idAdministrador && nombre=="EstadoCuenta" && !Equals(nuevo,"Activa"))
                throw new ArgumentException("No puedes desactivar tu propia cuenta de administrador.");
            if(entidad is Administradores admin && admin.IdUsuario==idAdministrador && nombre=="NivelPermiso" && !Equals(nuevo,"Completo"))
                throw new ArgumentException("No puedes quitarte el permiso Completo.");
            entry.Property(nombre).CurrentValue=nuevo;
        }
        if(entidad is Usuarios cuenta){if(cambio.Valores.ContainsKey("EstadoCuenta") || cambio.Valores.ContainsKey("Correo"))cuenta.VersionSesion++;cuenta.ActualizadoEn=DateTime.UtcNow;}
        db.HistorialAcciones.Add(new HistorialAcciones { IdUsuario=idAdministrador,Accion="Edicion administrativa",TablaAfectada=tipo.GetTableName()!,
            IdRegistro=valoresClave[0] as int?,Detalles="Campos: "+string.Join(", ",cambio.Valores.Keys),FechaAccion=DateTime.UtcNow });
        await db.SaveChangesAsync();return true;
    }
    private static object? Convertir(IProperty p,JsonElement valor)
    {
        if(valor.ValueKind==JsonValueKind.Null)
        {
            if(!p.IsNullable)throw new ArgumentException($"El campo {p.Name} es obligatorio.");return null;
        }
        object? dato;
        try{dato=JsonSerializer.Deserialize(valor.GetRawText(),p.ClrType);}
        catch(JsonException){throw new ArgumentException($"Valor no válido para {p.Name}.");}
        if(dato is string texto)
        {
            if(p.GetMaxLength() is int max && texto.Length>max)throw new ArgumentException($"{p.Name}: máximo {max} caracteres.");
            if(p.Name is "Correo" or "CorreoPublico" && !string.IsNullOrWhiteSpace(texto) && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(texto))throw new ArgumentException("El correo no es válido.");
            if(Estados.TryGetValue(p.Name,out var permitidos) && !permitidos.Contains(texto))throw new ArgumentException($"Valor no permitido para {p.Name}.");
        }
        if(dato is decimal importe && importe<0 && p.Name is "Precio" or "Deposito" or "Monto" or "MantenimientoMensual" or "MetrosCuadrados")
            throw new ArgumentException("Los importes no pueden ser negativos.");
        if(dato is decimal positivo && positivo<=0 && p.Name is "Precio" or "MetrosCuadrados")
            throw new ArgumentException($"{p.Name} debe ser mayor que cero.");
        if(p.IsForeignKey() && dato is int id && id<=0)throw new ArgumentException($"Indica un identificador válido para {p.Name}.");
        return dato;
    }
    public async Task<bool> CrearAdministrador(string correo,string passwordHash,DateTime ahora)
    {
        if(await db.Usuarios.AnyAsync(u=>u.Correo==correo))return false;
        var rol=await db.Roles.SingleOrDefaultAsync(r=>r.Nombre=="Administrador");
        if(rol is null)throw new ArgumentException("Ejecuta los catálogos SQL antes de crear el administrador.");
        var usuario=new Usuarios {IdRol=rol.IdRol,Nombre="Administrador",Apellido="General",Correo=correo,PasswordHash=passwordHash,Telefono="",EstadoCuenta="Activa",FechaRegistro=ahora};
        db.Usuarios.Add(usuario);
        // Guardar ambas entidades juntas conserva la creación atómica en SQL Server.
#if DATABASE_FIRST_GENERATED
        db.Administradores.Add(new Administradores {IdUsuarioNavigation=usuario,NivelPermiso="Completo"});
#else
        await db.SaveChangesAsync();db.Administradores.Add(new Administradores {IdUsuario=usuario.IdUsuario,NivelPermiso="Completo"});
#endif
        await db.SaveChangesAsync();return true;
    }
}
