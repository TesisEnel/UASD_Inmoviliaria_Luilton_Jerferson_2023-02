namespace Inmobiliaria.Contracts;

public sealed record FiltrosCatalogo(
    string? Buscar = null,
    int? Tipo = null,
    int? Provincia = null,
    decimal? PrecioMinimo = null,
    decimal? PrecioMaximo = null);
