using System.ComponentModel.DataAnnotations;
using System.Text.Json;
namespace Inmobiliaria.Contracts;
public sealed record AdminColumnaDto(string Nombre,string Tipo,bool Editable,bool Requerido,int? Longitud,bool Clave);
public sealed record AdminTablaDto(string Nombre,List<AdminColumnaDto> Columnas);
public sealed record AdminPaginaDto(string Tabla,int Pagina,int Total,List<Dictionary<string,JsonElement>> Filas);
public sealed class AdminCambioRequest
{
    [Required] public Dictionary<string,JsonElement> Claves { get; set; } = [];
    [Required] public Dictionary<string,JsonElement> Valores { get; set; } = [];
}
