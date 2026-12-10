-- F5: Payment (টাকা নেওয়া)

CREATE TABLE tblPayment (
    PaymentId       uuid         NOT NULL DEFAULT gen_random_uuid(),
    StudentId       uuid         NOT NULL,
    -- যে branch-এর কাউন্টারে টাকা নেওয়া হয়েছে (student-এর ভর্তির branch-এর থেকে আলাদা হতে পারে)
    BranchId        uuid         NOT NULL,
    -- পূর্ণ টাকা, সবসময় ধনাত্মক
    Amount          integer      NOT NULL,
    -- কখন টাকা নেওয়া হয়েছে (UTC)। collection report এই সময়ের বাংলাদেশি দিনে গোনে।
    ReceivedAt      timestamptz  NOT NULL,
    -- প্রতি branch-এ ১, ২, ৩ … ক্রমিক। tblBranchReceiptCounter থেকে, payment-এর একই transaction-এ।
    ReceiptSeq      integer      NOT NULL,
    -- ১০ digit: branchNo (৩ digit) + ReceiptSeq (৭ digit), যেমন 0010000001
    ReceiptNo       varchar(10)  NOT NULL,
    -- একই অনুরোধ আবার এলে (double-click, নেটওয়ার্ক retry) দ্বিতীয় payment যেন না হয়
    IdempotencyKey  varchar(100) NOT NULL,
    CreatedAt       timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT PK_tblPayment PRIMARY KEY (PaymentId),
    CONSTRAINT FK_tblPayment_tblStudent FOREIGN KEY (StudentId) REFERENCES tblStudent (StudentId),
    CONSTRAINT FK_tblPayment_tblBranch FOREIGN KEY (BranchId) REFERENCES tblBranch (BranchId),
    CONSTRAINT CK_tblPayment_Amount CHECK (Amount > 0),
    CONSTRAINT CK_tblPayment_ReceiptSeq CHECK (ReceiptSeq BETWEEN 1 AND 9999999),
    CONSTRAINT CK_tblPayment_ReceiptNo CHECK (ReceiptNo ~ '^[0-9]{10}$'),
    -- receipt নম্বরের শেষ ৭ digit আর ReceiptSeq সবসময় এক
    CONSTRAINT CK_tblPayment_ReceiptNo_Seq CHECK (CAST(substr(ReceiptNo, 4) AS integer) = ReceiptSeq),
    -- কোনো receipt নম্বর দুইবার হবে না (শেষ পাহারা, counter ভুল করলেও)
    CONSTRAINT UQ_tblPayment_ReceiptNo UNIQUE (ReceiptNo),
    CONSTRAINT UQ_tblPayment_BranchId_ReceiptSeq UNIQUE (BranchId, ReceiptSeq),
    CONSTRAINT UQ_tblPayment_IdempotencyKey UNIQUE (IdempotencyKey)
);

-- student-এর payment তালিকা ও মোট জমার হিসাব
CREATE INDEX IX_tblPayment_StudentId ON tblPayment (StudentId, ReceivedAt);
