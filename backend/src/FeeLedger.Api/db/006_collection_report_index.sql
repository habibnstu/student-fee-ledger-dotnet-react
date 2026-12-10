-- F7: দৈনিক collection report-এর জন্য index (নতুন table নেই)
-- Payment গোনা হয় (BranchId, ReceivedAt)-এর পরিসরে; তাই এই index দিয়ে দিনের payment সরাসরি পাওয়া যায়।
CREATE INDEX IX_tblPayment_BranchId_ReceivedAt ON tblPayment (BranchId, ReceivedAt);

-- Reversal গোনা হয় ReversedAt-এর দিনে; branch আসে মূল payment থেকে (join)।
CREATE INDEX IX_tblPaymentReversal_ReversedAt ON tblPaymentReversal (ReversedAt);
