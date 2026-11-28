using Inmobiliaria.Application;
using Inmobiliaria.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace Inmobiliaria.Api.Controllers;
[ApiController,Authorize,Route("api/v1/administracion"),RequestSizeLimit(128*1024)]
public sealed class AdministracionController(AdministracionService admin) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> Tablas()=>Ok(await admin.Tablas(User));
    [HttpGet("{tabla}")] public async Task<IActionResult> Listar(string tabla,int pagina=1,string? buscar=null)=>Ok(await admin.Listar(User,tabla,pagina,buscar));
    [HttpPut("{tabla}")] public async Task<IActionResult> Guardar(string tabla,AdminCambioRequest cambio)=>await admin.Guardar(User,tabla,cambio)?NoContent():NotFound();
}
