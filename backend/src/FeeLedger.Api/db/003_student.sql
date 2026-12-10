-- F3: ভর্তি (Student ও তার বাছা course)

CREATE TABLE tblStudent (
    StudentId      uuid         NOT NULL DEFAULT gen_random_uuid(),
    Name           varchar(150) NOT NULL,
    -- স্বাভাবিক রূপে রাখা হয়: 01XXXXXXXXX (১১ digit)
    Mobile         varchar(11)  NOT NULL,
    -- যে branch-এ ভর্তি হয়েছে (branch-এর due report এই branch দিয়ে হবে)
    BranchId       uuid         NOT NULL,
    ProgramId      uuid         NOT NULL,
    -- discount basis point: % × ১০০ (১২.৫৫% = ১২৫৫)
    DiscountBp     integer      NOT NULL,
    -- ভর্তির সময়ের হিসাব, সেভ করা। পরে course fee বদলালেও এগুলো বদলায় না।
    TotalFee       integer      NOT NULL,
    TotalDiscount  integer      NOT NULL,
    TotalPayable   integer      NOT NULL,
    CreatedAt      timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT PK_tblStudent PRIMARY KEY (StudentId),
    CONSTRAINT FK_tblStudent_tblBranch FOREIGN KEY (BranchId) REFERENCES tblBranch (BranchId),
    CONSTRAINT FK_tblStudent_tblProgram FOREIGN KEY (ProgramId) REFERENCES tblProgram (ProgramId),
    CONSTRAINT CK_tblStudent_Name CHECK (length(btrim(Name)) > 0),
    CONSTRAINT CK_tblStudent_Mobile CHECK (Mobile ~ '^01[3-9][0-9]{8}$'),
    CONSTRAINT CK_tblStudent_DiscountBp CHECK (DiscountBp BETWEEN 0 AND 10000),
    CONSTRAINT CK_tblStudent_TotalFee CHECK (TotalFee >= 0),
    CONSTRAINT CK_tblStudent_TotalDiscount CHECK (TotalDiscount BETWEEN 0 AND TotalFee),
    -- payable সবসময় fee − discount; ভুল হিসাব DB-তেই ঢুকতে পারবে না
    CONSTRAINT CK_tblStudent_TotalPayable CHECK (TotalPayable = TotalFee - TotalDiscount)
);

CREATE INDEX IX_tblStudent_BranchId ON tblStudent (BranchId);
CREATE INDEX IX_tblStudent_ProgramId ON tblStudent (ProgramId);

CREATE TABLE tblStudentCourse (
    StudentCourseId  uuid    NOT NULL DEFAULT gen_random_uuid(),
    StudentId        uuid    NOT NULL,
    CourseId         uuid    NOT NULL,
    -- ভর্তির মুহূর্তে course-এর fee-এর কপি। tblCourse.Fee পরে বদলালেও এটা অপরিবর্তিত।
    FeeAtAdmission   integer NOT NULL,
    -- এই course-এর ভাগের discount। সব course-এর যোগফল = tblStudent.TotalDiscount (app নিশ্চিত করে)।
    DiscountAmount   integer NOT NULL,
    CONSTRAINT PK_tblStudentCourse PRIMARY KEY (StudentCourseId),
    CONSTRAINT FK_tblStudentCourse_tblStudent FOREIGN KEY (StudentId) REFERENCES tblStudent (StudentId),
    CONSTRAINT FK_tblStudentCourse_tblCourse FOREIGN KEY (CourseId) REFERENCES tblCourse (CourseId),
    CONSTRAINT UQ_tblStudentCourse_StudentId_CourseId UNIQUE (StudentId, CourseId),
    CONSTRAINT CK_tblStudentCourse_FeeAtAdmission CHECK (FeeAtAdmission >= 0),
    CONSTRAINT CK_tblStudentCourse_DiscountAmount CHECK (DiscountAmount BETWEEN 0 AND FeeAtAdmission)
);

CREATE INDEX IX_tblStudentCourse_CourseId ON tblStudentCourse (CourseId);
