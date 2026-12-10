using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("payments/{paymentId:guid}/reversal")]
public class ReversalsController : ControllerBase
{
    private readonly ReversalsService service;

    public ReversalsController(ReversalsService service)
    {
        this.service = service;
    }

    [HttpPost]
    public async Task<IActionResult> Reverse(Guid paymentId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReversePaymentRequest? req)
    {
        var result = await service.Reverse(paymentId, req);
        return Created($"/students/{result.StudentId}", result);
    }
}
