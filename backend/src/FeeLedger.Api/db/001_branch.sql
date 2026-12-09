-- F1: Branch ও প্রতি branch-এর receipt counter

CREATE TABLE tblBranch (
    BranchId   uuid         NOT NULL DEFAULT gen_random_uuid(),
    -- receipt নম্বরের প্রথম ৩ digit
    BranchNo   integer      NOT NULL,
    Name       varchar(100) NOT NULL,
    CreatedAt  timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT PK_tblBranch PRIMARY KEY (BranchId),
    CONSTRAINT UQ_tblBranch_BranchNo UNIQUE (BranchNo),
    CONSTRAINT CK_tblBranch_BranchNo CHECK (BranchNo BETWEEN 1 AND 999),
    CONSTRAINT CK_tblBranch_Name CHECK (length(btrim(Name)) > 0)
);

-- একই নাম (বড়/ছোট হাতের অক্ষর নির্বিশেষে) দুইবার হবে না
CREATE UNIQUE INDEX UQ_tblBranch_Name ON tblBranch (lower(Name));

-- Receipt-এর ক্রমিক নম্বর। Payment-এর একই transaction-এ UPDATE ... SET LastSeq = LastSeq + 1
-- করা হবে (F5), তাই rollback হলে নম্বরও ফেরত যায় — gap বা duplicate হয় না।
CREATE TABLE tblBranchReceiptCounter (
    BranchId uuid    NOT NULL,
    LastSeq  integer NOT NULL DEFAULT 0,
    CONSTRAINT PK_tblBranchReceiptCounter PRIMARY KEY (BranchId),
    CONSTRAINT FK_tblBranchReceiptCounter_tblBranch FOREIGN KEY (BranchId) REFERENCES tblBranch (BranchId),
    -- ক্রমিক অংশ ৭ digit-এর বেশি হতে পারবে না
    CONSTRAINT CK_tblBranchReceiptCounter_LastSeq CHECK (LastSeq BETWEEN 0 AND 9999999)
);
