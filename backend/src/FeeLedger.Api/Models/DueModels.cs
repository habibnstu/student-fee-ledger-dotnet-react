namespace FeeLedger.Api.Models;

public class DueStudentRow
{
    public Guid StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public int TotalPayable { get; set; }
    public int TotalPaid { get; set; }
    public int Due { get; set; }
}

public class DueProgramGroup
{
    public Guid ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    /// <summary>এই program-এ কতজনের due আছে (তালিকা ছোট করা হলেও এই সংখ্যা সবার)।</summary>
    public int StudentCount { get; set; }
    public long TotalPayable { get; set; }
    public long TotalPaid { get; set; }
    public long TotalDue { get; set; }
    public bool Truncated { get; set; }
    public List<DueStudentRow> Students { get; set; } = new();
}

public class DueReportDto
{
    public Guid BranchId { get; set; }
    public int BranchNo { get; set; }
    public string BranchName { get; set; } = "";
    public int StudentCount { get; set; }
    public long TotalPayable { get; set; }
    public long TotalPaid { get; set; }
    public long TotalDue { get; set; }
    public List<DueProgramGroup> Programs { get; set; } = new();
}
