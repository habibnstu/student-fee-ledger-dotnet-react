namespace FeeLedger.Api.Models;

public class CourseDto
{
    public Guid CourseId { get; set; }
    public Guid ProgramId { get; set; }
    public string Name { get; set; } = "";
    public int Fee { get; set; }
}

public class ProgramDto
{
    public Guid ProgramId { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public List<CourseDto> Courses { get; set; } = new();
}

public record CreateCourseRequest(string? Name, int? Fee);
public record CreateProgramRequest(string? Name, List<CreateCourseRequest>? Courses);
public record UpdateCourseFeeRequest(int? Fee);
