-- F6: Payment reverse, আর payment/reversal যেন কখনো বদলানো বা মোছা না যায়

CREATE TABLE tblPaymentReversal (
    ReversalId   uuid         NOT NULL DEFAULT gen_random_uuid(),
    PaymentId    uuid         NOT NULL,
    -- কারণ বাধ্যতামূলক
    Reason       varchar(500) NOT NULL,
    -- কবে reverse করা হয়েছে। collection report এই সময়ের বাংলাদেশি দিনে reversal গোনে,
    -- মূল payment-এর branch-এ। তাই payment-এর receivedAt-এর দিনের report কখনো বদলায় না।
    ReversedAt   timestamptz  NOT NULL,
    CONSTRAINT PK_tblPaymentReversal PRIMARY KEY (ReversalId),
    CONSTRAINT FK_tblPaymentReversal_tblPayment FOREIGN KEY (PaymentId) REFERENCES tblPayment (PaymentId),
    -- একটা payment একবারই reverse হয়। দ্বিতীয়বার চেষ্টা করলে DB নিজেই আটকায় (app-এ 409)।
    CONSTRAINT UQ_tblPaymentReversal_PaymentId UNIQUE (PaymentId),
    CONSTRAINT CK_tblPaymentReversal_Reason CHECK (length(btrim(Reason)) > 0)
);

-- Append-only: ভুল হলে মুছে নয়, reverse করে ঠিক করতে হয়। app-এ ভুল থাকলে বা কেউ সরাসরি DB-তে গেলেও
-- payment ও reversal-এর কোনো সারি বদলানো বা মোছা যাবে না।
-- (TRUNCATE এই trigger আটকায় না; সেটা আটকাতে production-এ app-এর DB user-কে TRUNCATE অধিকার দেওয়া যাবে না।)
CREATE FUNCTION fnForbidModification() RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION '% শুধু যোগ করা যায় (append-only); % করা যাবে না। ভুল হলে reverse করুন।', TG_TABLE_NAME, TG_OP
        USING ERRCODE = 'restrict_violation';
END;
$$;

CREATE TRIGGER TR_tblPayment_AppendOnly
    BEFORE UPDATE OR DELETE ON tblPayment
    FOR EACH ROW EXECUTE FUNCTION fnForbidModification();

CREATE TRIGGER TR_tblPaymentReversal_AppendOnly
    BEFORE UPDATE OR DELETE ON tblPaymentReversal
    FOR EACH ROW EXECUTE FUNCTION fnForbidModification();
