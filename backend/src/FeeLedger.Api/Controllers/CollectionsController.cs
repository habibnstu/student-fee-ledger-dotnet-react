using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("branches/{branchId:guid}/collections")]
public class CollectionsController : ControllerBase
{
    private readonly CollectionsService service;

    public CollectionsController(CollectionsService service)
    {
        this.service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get(Guid branchId, string? date) => Ok(await service.Get(branchId, date));
}
