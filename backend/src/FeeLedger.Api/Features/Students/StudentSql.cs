namespace FeeLedger.Api.Features.Students;

/// <summary>
/// "মোট জমা"-র হিসাব একটাই জায়গায়, যাতে তালিকা, details আর payment-এর due একই নিয়মে চলে।
/// </summary>
public static class StudentSql
{
    /// <summary>
    /// reverse না হওয়া সব payment-এর যোগফল (SQL expression)। studentIdColumn যেমন "s.StudentId"।
    /// due = totalPayable − এই সংখ্যা। reverse হওয়া payment এখানে গোনা হয় না, তাই reverse করলে due ফিরে বাড়ে।
    /// </summary>
    public static string PaidAmount(string studentIdColumn) =>
        $@"COALESCE((SELECT SUM(p.Amount) FROM tblPayment p
                     WHERE p.StudentId = {studentIdColumn}
                       AND NOT EXISTS (SELECT 1 FROM tblPaymentReversal r WHERE r.PaymentId = p.PaymentId)), 0)::int";
}
