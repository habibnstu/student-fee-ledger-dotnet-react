namespace FeeLedger.Api.Models;

public class StudentCourseDto
{
    public Guid CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public int Fee { get; set; }
    public int Discount { get; set; }
    public int Payable { get; set; }
}

public class StudentDto
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    public decimal DiscountPercent { get; set; }
    public int DiscountBp { get; set; }
    public int TotalFee { get; set; }
    public int TotalDiscount { get; set; }
    public int TotalPayable { get; set; }
    // reverse না হওয়া সব payment-এর যোগফল (StudentSql.PaidAmount)।
    public int TotalPaid { get; set; }
    // due কখনো column-এ জমা থাকে না; প্রতিবার totalPayable − totalPaid থেকে বের হয়।
    public int Due => TotalPayable - TotalPaid;
    public DateTime CreatedAt { get; set; }
    public List<StudentCourseDto> Courses { get; set; } = new();
}

public class StudentDetailDto : StudentDto
{
    // এই student-এর payment, নতুন আগে। (reversal F6-এ যোগ হবে)
    public List<PaymentDto> Payments { get; set; } = new();
}

public class StudentListItemDto
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    public int TotalPayable { get; set; }
    public int TotalPaid { get; set; }
    public int Due => TotalPayable - TotalPaid;
    public DateTime CreatedAt { get; set; }
}

public record StudentListResponse(List<StudentListItemDto> Items, int Total, int Limit, int Offset);

public record CreateStudentRequest(
    string? Name,
    string? Mobile,
    Guid? BranchId,
    Guid? ProgramId,
    List<Guid>? CourseIds,
    decimal? DiscountPercent);
