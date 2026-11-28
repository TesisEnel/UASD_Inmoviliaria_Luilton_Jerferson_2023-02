using Inmobiliaria.Application;
using Inmobiliaria.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inmobiliaria.Api.Controllers;

[ApiController, Authorize, Route("api/v1/vendedor/perfil")]
public sealed class PerfilAsesorController(PerfilAsesorService perfiles) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PerfilAsesorDto>> Propio()
    {
        var perfil = await perfiles.Propio(User);
        return perfil is null ? NotFound() : Ok(perfil);
    }
    [HttpPut]
    public async Task<IActionResult> Guardar(PerfilAsesorRequest perfil) =>
        await perfiles.Guardar(User, perfil) ? NoContent() : NotFound();
}
