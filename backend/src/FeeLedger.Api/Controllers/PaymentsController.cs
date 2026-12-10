using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("students/{studentId:guid}/payments")]
public class PaymentsController : ControllerBase
{
    private readonly PaymentsService service;

    public PaymentsController(PaymentsService service)
    {
        this.service = service;
    }

    [HttpPost]
    public async Task<IActionResult> Create(Guid studentId, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreatePaymentRequest? req)
    {
        var outcome = await service.Create(studentId, req, Request.Headers["Idempotency-Key"].ToString());
        if (outcome.Replayed)
        {
            // একই অনুরোধ আবার এসেছে (double-click বা retry): আগের payment-ই ফেরত, নতুন কিছু তৈরি হয়নি
            Response.Headers["Idempotent-Replayed"] = "true";
            return Ok(outcome.Result);
        }
        return Created($"/students/{studentId}", outcome.Result);
    }
}
