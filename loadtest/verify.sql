-- Load test-এর পর হিসাব ঠিক আছে কিনা: প্রতিটা শূন্য-সারি বা "ok" হওয়ার কথা।
-- চালানো: docker exec -i feeledger-postgres psql -U postgres -d feeledger < loadtest/verify.sql

-- ১. প্রতি branch-এ receipt ১..N, gap ও duplicate নেই, counter-এর সাথে মেলে (এই query শুধু গোলমাল থাকলে সারি দেয়)
SELECT b.BranchNo, count(p.*) AS payments, max(p.ReceiptSeq) AS max_seq, count(DISTINCT p.ReceiptSeq) AS distinct_seq, c.LastSeq
FROM tblBranch b
JOIN tblBranchReceiptCounter c ON c.BranchId = b.BranchId
LEFT JOIN tblPayment p ON p.BranchId = b.BranchId
GROUP BY b.BranchNo, c.LastSeq
HAVING count(p.*) <> COALESCE(max(p.ReceiptSeq), 0) OR count(p.*) <> count(DISTINCT p.ReceiptSeq) OR count(p.*) <> c.LastSeq;

-- ২. কেউ due-র বেশি দেয়নি (গোলমাল থাকলে সারি আসবে)
SELECT s.StudentId, s.TotalPayable,
       COALESCE((SELECT SUM(p.Amount) FROM tblPayment p WHERE p.StudentId = s.StudentId
                 AND NOT EXISTS (SELECT 1 FROM tblPaymentReversal r WHERE r.PaymentId = p.PaymentId)), 0) AS paid
FROM tblStudent s
WHERE COALESCE((SELECT SUM(p.Amount) FROM tblPayment p WHERE p.StudentId = s.StudentId
                AND NOT EXISTS (SELECT 1 FROM tblPaymentReversal r WHERE r.PaymentId = p.PaymentId)), 0) > s.TotalPayable;

-- ৩. সারাংশ
SELECT (SELECT count(*) FROM tblPayment) AS total_payments,
       (SELECT count(DISTINCT IdempotencyKey) FROM tblPayment) AS distinct_keys;
