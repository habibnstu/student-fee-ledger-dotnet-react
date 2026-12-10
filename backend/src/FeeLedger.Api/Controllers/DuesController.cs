using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("branches/{branchId:guid}/dues")]
public class DuesController : ControllerBase
{
    private readonly DuesService service;

    public DuesController(DuesService service)
    {
        this.service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get(Guid branchId) => Ok(await service.Get(branchId));
}
