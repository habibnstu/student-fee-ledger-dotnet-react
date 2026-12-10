namespace FeeLedger.Api.Features.Students;

/// <summary>
/// "মোট জমা"-র হিসাব একটাই জায়গায়, যাতে তালিকা, details আর payment-এর due একই নিয়মে চলে।
/// F6-এ reversal যোগ হলে শুধু এখানে বদলাতে হবে।
/// </summary>
public static class StudentSql
{
    /// <summary>
    /// reverse না হওয়া সব payment-এর যোগফল (SQL expression)। studentIdColumn যেমন "s.StudentId"।
    /// </summary>
    public static string PaidAmount(string studentIdColumn) =>
        $"COALESCE((SELECT SUM(p.Amount) FROM tblPayment p WHERE p.StudentId = {studentIdColumn}), 0)::int";
}
