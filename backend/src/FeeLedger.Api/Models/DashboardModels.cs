namespace FeeLedger.Api.Models;

/// <summary>Dashboard-এ প্রতিটা branch-এর এক সারির সারসংক্ষেপ। "Branch-এর student" = যে branch-এ ভর্তি হয়েছে।</summary>
public class DashboardBranchRow
{
    public Guid BranchId { get; set; }
    public int BranchNo { get; set; }
    public string Name { get; set; } = "";
    public int StudentCount { get; set; }
    public int StudentsWithDue { get; set; }
    public long TotalPayable { get; set; }
    public long TotalPaid { get; set; }
    public long TotalDue { get; set; }
}

public class DashboardDto
{
    public int BranchCount { get; set; }
    public int ProgramCount { get; set; }
    public int CourseCount { get; set; }
    public int StudentCount { get; set; }
    public int StudentsWithDue { get; set; }

    public long TotalPayable { get; set; }
    /// <summary>reverse না হওয়া সব payment-এর যোগফল।</summary>
    public long TotalPaid { get; set; }
    public long TotalDue { get; set; }

    /// <summary>আজকের তারিখ (বাংলাদেশের দিন), YYYY-MM-DD।</summary>
    public string Today { get; set; } = "";
    public int TodayPaymentCount { get; set; }
    public long TodayPaymentTotal { get; set; }
    public long TodayReversalTotal { get; set; }
    public long TodayNet { get; set; }

    public List<DashboardBranchRow> Branches { get; set; } = new();
}
