namespace FeeLedger.Api.Models;

public class BranchDto
{
    public Guid BranchId { get; set; }
    public int BranchNo { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public record CreateBranchRequest(string? Name, int? BranchNo);
