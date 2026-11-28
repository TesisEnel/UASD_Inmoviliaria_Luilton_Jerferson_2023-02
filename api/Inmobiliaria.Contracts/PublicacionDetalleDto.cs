namespace Inmobiliaria.Contracts;

public sealed record PublicacionDetalleDto(
    int IdPublicacion, string Titulo, string Descripcion, string TipoPropiedad,
    string Ciudad, string Sector, int Habitaciones, int Banos, int Parqueos,
    decimal MetrosCuadrados, decimal Precio, string Moneda,
    decimal? Deposito, decimal? MantenimientoMensual)
{
    public AsesorPublicoDto? Asesor { get; init; }
}
