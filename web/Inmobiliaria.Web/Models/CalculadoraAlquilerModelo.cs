using System.ComponentModel.DataAnnotations;

namespace Inmobiliaria.Web.Models;

public sealed class CalculadoraAlquilerModelo
{
    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "La renta debe ser mayor que cero.")]
    public decimal Renta { get; set; }
    [Range(1, 12, ErrorMessage = "Indica entre 1 y 12 meses adelantados.")]
    public int Meses { get; set; } = 1;
    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "El depósito no puede ser negativo.")]
    public decimal? Deposito { get; set; }
    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "El mantenimiento no puede ser negativo.")]
    public decimal? Mantenimiento { get; set; }
    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Los otros gastos no pueden ser negativos.")]
    public decimal Otros { get; set; }
    public decimal Total => Renta * Meses + (Deposito ?? 0) + (Mantenimiento ?? 0) + Otros;
    public bool Completo => Deposito is not null && Mantenimiento is not null;
    public CalculadoraAlquilerModelo Copia() => new() { Renta=Renta, Meses=Meses, Deposito=Deposito, Mantenimiento=Mantenimiento, Otros=Otros };
}
