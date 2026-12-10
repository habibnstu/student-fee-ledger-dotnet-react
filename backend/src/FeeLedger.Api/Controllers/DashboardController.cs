using FeeLedger.Api.BusinessLayer;
using Microsoft.AspNetCore.Mvc;

namespace FeeLedger.Api.Controllers;

[Route("dashboard")]
public class DashboardController : ControllerBase
{
    private readonly DashboardService service;

    public DashboardController(DashboardService service)
    {
        this.service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await service.Get());
}
