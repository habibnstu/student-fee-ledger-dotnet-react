using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("")]
public class ProgramsController : ControllerBase
{
    private readonly ProgramsService service;

    public ProgramsController(ProgramsService service)
    {
        this.service = service;
    }

    [HttpGet("programs")]
    public async Task<IActionResult> GetAll() => Ok(await service.GetAll());

    [HttpPost("programs")]
    public async Task<IActionResult> Create([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateProgramRequest? req)
    {
        var program = await service.Create(req);
        return Created($"/programs/{program.ProgramId}", program);
    }

    [HttpPatch("courses/{courseId:guid}")]
    public async Task<IActionResult> UpdateFee(Guid courseId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UpdateCourseFeeRequest? req) =>
        Ok(await service.UpdateFee(courseId, req));
}
