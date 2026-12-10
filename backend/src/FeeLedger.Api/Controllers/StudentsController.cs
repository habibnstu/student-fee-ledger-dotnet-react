using FeeLedger.Api.BusinessLayer;
using FeeLedger.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FeeLedger.Api.Controllers;

[Route("students")]
public class StudentsController : ControllerBase
{
    private readonly StudentsService service;

    public StudentsController(StudentsService service)
    {
        this.service = service;
    }

    [HttpGet]
    public async Task<IActionResult> List(string? q, int? limit, int? offset) =>
        Ok(await service.List(q, limit, offset));

    [HttpGet("{studentId:guid}")]
    public async Task<IActionResult> GetById(Guid studentId) => Ok(await service.GetById(studentId));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateStudentRequest? req)
    {
        var student = await service.Create(req);
        return Created($"/students/{student.StudentId}", student);
    }
}
