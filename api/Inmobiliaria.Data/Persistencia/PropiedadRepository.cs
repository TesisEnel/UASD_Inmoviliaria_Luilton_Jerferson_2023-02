using System.Linq.Expressions;
using Inmobiliaria.Application;
using Inmobiliaria.Application.Persistencia;
using Inmobiliaria.Contracts;
using Microsoft.EntityFrameworkCore;
#if DATABASE_FIRST_GENERATED
using Inmobiliaria.Data.Entities.DatabaseFirst;
#else
using Inmobiliaria.Data.Entities;
#endif

namespace Inmobiliaria.Data.Persistencia;

internal sealed class PropiedadRepository(ContextoDatos db) : IPropiedadRepository, IArchivoRepository
{
    private static readonly Expression<Func<Propiedades, PropiedadDto>> Proyectar = p => new PropiedadDto
    {
        IdPropiedad = p.IdPropiedad,
        IdTipoPropiedad = p.IdTipoPropiedad,
        IdProvincia = p.IdProvincia,
        Titulo = p.Titulo,
        Descripcion = p.Descripcion,
        Ciudad = p.Ciudad,
        Sector = p.Sector,
        Direccion = p.Direccion,
        Habitaciones = p.Habitaciones,
        Banos = p.Banos,
        Parqueos = p.Parqueos,
        MetrosCuadrados = p.MetrosCuadrados,
        EstadoPropiedad = p.EstadoPropiedad,
        EliminadoEn = p.EliminadoEn
    };

    public Task<string?> NombreTipo(int id) => db.TiposPropiedad.AsNoTracking()
        .Where(t => t.IdTipoPropiedad == id).Select(t => t.Nombre).FirstOrDefaultAsync();

    public Task<bool> ExisteProvincia(int id) => db.Provincias.AnyAsync(p => p.IdProvincia == id);

    public async Task<int?> Guardar(int idVendedor, PropiedadDto propiedad, DateTime ahora)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        if (propiedad.IdPropiedad != 0) await Bloquear(propiedad.IdPropiedad);
        Propiedades entidad;
        if (propiedad.IdPropiedad == 0)
        {
            entidad = new Propiedades
            {
                IdVendedor = idVendedor,
                EstadoPropiedad = "Disponible",
                FechaCreacion = ahora
            };
            db.Propiedades.Add(entidad);
        }
        else
        {
            var actual = await Propias(idVendedor).SingleOrDefaultAsync(p => p.IdPropiedad == propiedad.IdPropiedad);
            if (actual is null)
                return null;

            entidad = actual;
            entidad.ActualizadoEn = ahora;
        }

        entidad.IdTipoPropiedad = propiedad.IdTipoPropiedad;
        entidad.IdProvincia = propiedad.IdProvincia;
        entidad.Titulo = propiedad.Titulo;
        entidad.Descripcion = propiedad.Descripcion;
        entidad.Ciudad = propiedad.Ciudad;
        entidad.Sector = propiedad.Sector;
        entidad.Direccion = propiedad.Direccion;
        entidad.Habitaciones = propiedad.Habitaciones;
        entidad.Banos = propiedad.Banos;
        entidad.Parqueos = propiedad.Parqueos;
        entidad.MetrosCuadrados = propiedad.MetrosCuadrados;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return entidad.IdPropiedad;
    }

    public Task<PropiedadDto?> Buscar(int idVendedor, int id) => Propias(idVendedor).AsNoTracking()
        .Where(p => p.IdPropiedad == id).Select(Proyectar).SingleOrDefaultAsync();

    public Task<List<PropiedadDto>> Listar(int idVendedor, Expression<Func<PropiedadDto, bool>> criterio) =>
        Propias(idVendedor).AsNoTracking().Select(Proyectar).Where(criterio)
            .OrderByDescending(p => p.IdPropiedad).ToListAsync();

    public async Task<EstadoEliminacion> Eliminar(int idVendedor, int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await Bloquear(id);
        var propiedad = await Propias(idVendedor).SingleOrDefaultAsync(p => p.IdPropiedad == id);
        if (propiedad is null)
            return EstadoEliminacion.NoEncontrada;

        var solicitudes = from s in db.Solicitudes join a in db.Publicaciones on s.IdPublicacion equals a.IdPublicacion
            where a.IdPropiedad == id select s.IdSolicitud;
        if (await db.Reservaciones.AnyAsync(r => solicitudes.Contains(r.IdSolicitud) && r.FechaFin > DateTime.UtcNow && (r.EstadoReservacion == "Pendiente" || r.EstadoReservacion == "Confirmada"))
            || await db.Contratos.AnyAsync(c => solicitudes.Contains(c.IdSolicitud)
                && c.EstadoContrato != "Cancelado" && c.EstadoContrato != "Finalizado" && c.EstadoContrato != "Completado"
                && c.EstadoContrato != "Rescindido" && c.EstadoContrato != "Expirado" && c.EstadoContrato != "Rechazado"))
            return EstadoEliminacion.ConCompromisosActivos;
        propiedad.EliminadoEn = DateTime.UtcNow;
        propiedad.ActualizadoEn = propiedad.EliminadoEn;
        var publicaciones = await db.Publicaciones.Where(p => p.IdPropiedad == id && p.EstadoPublicacion == "Publicada").ToListAsync();
        foreach (var publicacion in publicaciones) publicacion.EstadoPublicacion = "Pausada";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return EstadoEliminacion.Eliminada;
    }

    public Task<List<TipoPropiedadDto>> TiposDeAlquiler() => db.TiposPropiedad.AsNoTracking()
        .Where(t => t.Nombre == "Apartamento" || t.Nombre == "Casa" || t.Nombre == "Finca" || t.Nombre == "Solar")
        .Select(t => new TipoPropiedadDto(t.IdTipoPropiedad, t.Nombre)).ToListAsync();

    public Task<List<ProvinciaDto>> Provincias() => db.Provincias.AsNoTracking().OrderBy(p => p.Nombre)
        .Select(p => new ProvinciaDto(p.IdProvincia, p.Nombre)).ToListAsync();

    public Task<PropiedadPublicable?> BuscarPublicable(int idVendedor, int idPropiedad) =>
        Propias(idVendedor).AsNoTracking().Where(p => p.IdPropiedad == idPropiedad)
            .Select(p => new PropiedadPublicable(p.EstadoPropiedad,
                db.TiposPropiedad.Where(t => t.IdTipoPropiedad == p.IdTipoPropiedad)
                    .Select(t => t.Nombre).FirstOrDefault()))
            .SingleOrDefaultAsync();

    public async Task<int> Publicar(PublicacionRequest solicitud, DateTime ahora)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await Bloquear(solicitud.IdPropiedad);
        if (!await db.Propiedades.AnyAsync(p => p.IdPropiedad == solicitud.IdPropiedad && p.EliminadoEn == null && p.EstadoPropiedad == "Disponible"))
            throw new ArgumentException("La propiedad ya no está disponible.");
        var publicacion = await db.Publicaciones
            .Where(a => a.IdPropiedad == solicitud.IdPropiedad && a.TipoOperacion == "Alquiler" &&
                a.EstadoPublicacion == "Publicada")
            .OrderByDescending(a => a.IdPublicacion)
            .FirstOrDefaultAsync();
        if (publicacion is null)
        {
            publicacion = new Publicaciones
            {
                IdPropiedad = solicitud.IdPropiedad,
                TipoOperacion = "Alquiler",
                EstadoPublicacion = "Publicada",
                FechaCreacion = ahora,
                FechaPublicacion = ahora
            };
            db.Publicaciones.Add(publicacion);
        }
        publicacion.Precio = solicitud.Precio;
        publicacion.Moneda = solicitud.Moneda;
        publicacion.Deposito = solicitud.Deposito;
        publicacion.MantenimientoMensual = solicitud.MantenimientoMensual;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return publicacion.IdPublicacion;
    }

    public Task<List<PublicacionResumenDto>> Catalogo(string? moneda, int pagina, DateTime ahora,
        FiltrosCatalogo? filtros = null)
    {
        var buscar = filtros?.Buscar?.Trim();
        var query = Publicas(ahora).Where(p => !db.Publicaciones.Any(a =>
                a.IdPropiedad == p.Anuncio.IdPropiedad && a.TipoOperacion == "Alquiler" &&
                a.EstadoPublicacion == "Publicada" && a.IdPublicacion > p.Anuncio.IdPublicacion))
            .Where(p => moneda == null || p.Anuncio.Moneda == moneda);
        if (!string.IsNullOrEmpty(buscar))
            query = query.Where(p => p.Propiedad.Titulo.Contains(buscar) ||
                p.Propiedad.Ciudad.Contains(buscar) || p.Propiedad.Sector.Contains(buscar));
        if (filtros?.Tipo is int tipo) query = query.Where(p => p.Propiedad.IdTipoPropiedad == tipo);
        if (filtros?.Provincia is int provincia) query = query.Where(p => p.Propiedad.IdProvincia == provincia);
        if (filtros?.PrecioMinimo is decimal minimo) query = query.Where(p => p.Anuncio.Precio >= minimo);
        if (filtros?.PrecioMaximo is decimal maximo) query = query.Where(p => p.Anuncio.Precio <= maximo);
        return query
            .OrderByDescending(p => p.Anuncio.IdPublicacion)
            .Skip((pagina - 1) * 20).Take(20)
            .Select(p => new PublicacionResumenDto(p.Anuncio.IdPublicacion, p.Propiedad.Titulo,
                p.Propiedad.Ciudad, p.Propiedad.Sector, p.Propiedad.Habitaciones, p.Propiedad.Banos,
                p.Anuncio.Precio, p.Anuncio.Moneda, p.Anuncio.Deposito, p.Anuncio.MantenimientoMensual))
            .ToListAsync();
    }

    public Task<PublicacionDetalleDto?> DetallePublico(int idPublicacion, DateTime ahora) =>
        Publicas(ahora).Where(p => p.Anuncio.IdPublicacion == idPublicacion)
            .Select(p => new PublicacionDetalleDto(p.Anuncio.IdPublicacion, p.Propiedad.Titulo,
                p.Propiedad.Descripcion, p.Tipo.Nombre, p.Propiedad.Ciudad, p.Propiedad.Sector,
                p.Propiedad.Habitaciones, p.Propiedad.Banos, p.Propiedad.Parqueos, p.Propiedad.MetrosCuadrados,
                p.Anuncio.Precio, p.Anuncio.Moneda, p.Anuncio.Deposito, p.Anuncio.MantenimientoMensual)
            {
                Asesor = p.Vendedor.PerfilPublico ? new AsesorPublicoDto(p.Vendedor.NombrePublico ?? "Vendedor",
                    p.Vendedor.PresentacionPublica, p.Vendedor.TelefonoPublico, p.Vendedor.CorreoPublico, p.Vendedor.FotoPublicaUrl) { TipoVendedor = p.Vendedor.TipoVendedor, FotoSubidaUrl = p.Vendedor.FotoArchivo == null ? null : "/api/v1/asesores/" + p.Vendedor.IdVendedor + "/foto/" + p.Vendedor.FotoArchivo } : null
            })
            .SingleOrDefaultAsync();

    // Catálogo y detalle comparten las mismas restricciones de visibilidad pública.
    private IQueryable<PublicacionVisible> Publicas(DateTime ahora) =>
        from anuncio in db.Publicaciones.AsNoTracking()
        join propiedad in db.Propiedades on anuncio.IdPropiedad equals propiedad.IdPropiedad
        join vendedor in db.Vendedores on propiedad.IdVendedor equals vendedor.IdVendedor
        join usuario in db.Usuarios on vendedor.IdUsuario equals usuario.IdUsuario
        join tipo in db.TiposPropiedad on propiedad.IdTipoPropiedad equals tipo.IdTipoPropiedad
        where anuncio.TipoOperacion == "Alquiler" && anuncio.EstadoPublicacion == "Publicada"
            && propiedad.EliminadoEn == null && propiedad.EstadoPropiedad == "Disponible" && vendedor.CuentaAprobada
            && vendedor.EstadoAprobacion == "Aprobado" && usuario.EstadoCuenta == "Activa"
            && (tipo.Nombre == "Apartamento" || tipo.Nombre == "Casa" || tipo.Nombre == "Finca" || tipo.Nombre == "Solar")
            && !db.Suspensiones.Any(s => s.IdUsuario == usuario.IdUsuario && s.Activa
                && s.FechaInicio <= ahora && (s.FechaFin == null || s.FechaFin > ahora))
        select new PublicacionVisible { Anuncio = anuncio, Propiedad = propiedad, Tipo = tipo, Vendedor = vendedor };

    private sealed class PublicacionVisible
    {
        public Publicaciones Anuncio { get; init; } = null!;
        public Propiedades Propiedad { get; init; } = null!;
        public TiposPropiedad Tipo { get; init; } = null!;
        public Vendedores Vendedor { get; init; } = null!;
    }

    private IQueryable<Propiedades> Propias(int idVendedor) => db.Propiedades.Where(p => p.IdVendedor == idVendedor && p.EliminadoEn == null);
    private Task<int> Bloquear(int id) => db.Database.ExecuteSqlInterpolatedAsync($"SELECT IdPropiedad FROM dbo.Propiedades WITH (UPDLOCK,HOLDLOCK) WHERE IdPropiedad={id}");

    public Task<List<PropiedadDto>> Archivadas(int vendedor) => db.Propiedades.AsNoTracking()
        .Where(p => p.IdVendedor == vendedor && p.EliminadoEn != null).OrderByDescending(p => p.EliminadoEn).Select(Proyectar).ToListAsync();

    public async Task<bool> Restaurar(int vendedor, int propiedad)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await Bloquear(propiedad);
        var entidad = await db.Propiedades.SingleOrDefaultAsync(p => p.IdPropiedad == propiedad && p.IdVendedor == vendedor && p.EliminadoEn != null);
        if (entidad is null) return false;
        entidad.EliminadoEn = null; entidad.ActualizadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync(); await tx.CommitAsync(); return true;
    }

    public Task<List<PublicacionGestionDto>> PublicacionesPropias(int vendedor) => (
        from a in db.Publicaciones.AsNoTracking() join p in db.Propiedades on a.IdPropiedad equals p.IdPropiedad
        where p.IdVendedor == vendedor && p.EliminadoEn == null orderby a.IdPublicacion descending
        select new PublicacionGestionDto(a.IdPublicacion, p.IdPropiedad, p.Titulo, a.EstadoPublicacion, a.Precio, a.Moneda)
        {
            Deposito = a.Deposito,
            MantenimientoMensual = a.MantenimientoMensual
        }).ToListAsync();

    public async Task<EstadoCambioPublicacion> CambiarPublicacion(int vendedor, int publicacion, bool publicar)
    {
        var propiedadId = await db.Publicaciones.Where(a => a.IdPublicacion == publicacion).Select(a => (int?)a.IdPropiedad).SingleOrDefaultAsync();
        if (propiedadId is null) return EstadoCambioPublicacion.NoEncontrada;
        await using var tx = await db.Database.BeginTransactionAsync();
        await Bloquear(propiedadId.Value);
        var propiedad = await Propias(vendedor).SingleOrDefaultAsync(p => p.IdPropiedad == propiedadId);
        if (propiedad is null) return EstadoCambioPublicacion.NoEncontrada;
        var anuncio = await db.Publicaciones.SingleAsync(a => a.IdPublicacion == publicacion);
        if (publicar && (propiedad.EstadoPropiedad != "Disponible" || anuncio.EstadoPublicacion is not ("Pausada" or "Publicada")
            || anuncio.TipoOperacion != "Alquiler" || !ReglasAlquiler.TipoPermitido(await NombreTipo(propiedad.IdTipoPropiedad) ?? "")))
            return EstadoCambioPublicacion.NoDisponible;
        if (!publicar && anuncio.EstadoPublicacion is not ("Publicada" or "Pausada")) return EstadoCambioPublicacion.NoDisponible;
        anuncio.EstadoPublicacion = publicar ? "Publicada" : "Pausada";
        if (publicar) anuncio.FechaPublicacion = DateTime.UtcNow;
        await db.SaveChangesAsync(); await tx.CommitAsync(); return EstadoCambioPublicacion.Guardada;
    }
}
