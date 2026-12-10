namespace FeeLedger.Api.Features.Students;

/// <summary>
/// টাকার হিসাব। সব পূর্ণ সংখ্যা, floating point নয়, তাই ৮৭.৫ → ৮৮ ঠিকমতো হয়।
/// Frontend-এর preview (frontend/src/lib/money.js) ঠিক এই একই নিয়মে চলে।
/// </summary>
public static class Money
{
    /// <summary>discount = (totalFee × bp + 5000) / 10000, পূর্ণসংখ্যার ভাগ। ঠিক .৫ হলে উপরে।</summary>
    public static int DiscountOf(long totalFee, int bp) => (int)((totalFee * bp + 5000) / 10000);

    /// <summary>
    /// মোট discount (DiscountOf) কে course-গুলোর মধ্যে এমনভাবে ভাগ করে যেন যোগফল ঠিক মোট discount-এর সমান হয়।
    /// প্রতি course-এর নিচের অংশ (floor) আগে দিয়ে, বাকিটা সবচেয়ে বড় ভগ্নাংশ-বাকি যার, তাকে ১ করে (সমান হলে আগের course আগে)।
    /// প্রতিটা course-এর হিসাব আলাদা round করলে যোগফল মোটের সাথে ১-২ টাকা অমিল হতো।
    /// </summary>
    public static int[] AllocateDiscount(IReadOnlyList<int> fees, int bp)
    {
        var total = DiscountOf(fees.Sum(f => (long)f), bp);
        var shares = new int[fees.Count];
        var remainders = new long[fees.Count];
        long assigned = 0;

        for (var i = 0; i < fees.Count; i++)
        {
            var scaled = (long)fees[i] * bp;
            shares[i] = (int)(scaled / 10000);
            remainders[i] = scaled % 10000;
            assigned += shares[i];
        }

        var leftover = total - assigned;
        var order = Enumerable.Range(0, fees.Count)
            .Where(i => remainders[i] > 0)
            .OrderByDescending(i => remainders[i])
            .ThenBy(i => i)
            .ToList();

        foreach (var i in order)
        {
            if (leftover <= 0) break;
            shares[i]++;
            leftover--;
        }

        if (leftover != 0)
            throw new InvalidOperationException("Discount ভাগ মেলেনি।");
        return shares;
    }
}
