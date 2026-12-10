using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("branches")]
public class BranchesController : ControllerBase
{
    private readonly BranchesService service;

    public BranchesController(BranchesService service)
    {
        this.service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await service.GetAll());

    [HttpPost]
    public async Task<IActionResult> Create([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateBranchRequest? req)
    {
        var branch = await service.Create(req);
        return Created($"/branches/{branch.BranchId}", branch);
    }
}
