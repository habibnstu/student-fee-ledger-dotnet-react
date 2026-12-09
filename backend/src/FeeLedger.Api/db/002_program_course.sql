-- F2: Program ও Course

CREATE TABLE tblProgram (
    ProgramId  uuid         NOT NULL DEFAULT gen_random_uuid(),
    Name       varchar(150) NOT NULL,
    CreatedAt  timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT PK_tblProgram PRIMARY KEY (ProgramId),
    CONSTRAINT CK_tblProgram_Name CHECK (length(btrim(Name)) > 0)
);

-- একই নামে দুইটা program নয় (বড়/ছোট হাতের অক্ষর নির্বিশেষে)
CREATE UNIQUE INDEX UQ_tblProgram_Name ON tblProgram (lower(Name));

CREATE TABLE tblCourse (
    CourseId   uuid         NOT NULL DEFAULT gen_random_uuid(),
    ProgramId  uuid         NOT NULL,
    Name       varchar(150) NOT NULL,
    -- বর্তমান fee, পূর্ণ টাকা। ভর্তির সময় এটা tblStudentCourse.FeeAtAdmission-এ কপি হবে (F3),
    -- তাই পরে এটা বদলালে পুরনো student অপরিবর্তিত থাকবে।
    Fee        integer      NOT NULL,
    -- program-এ course যে ক্রমে দেওয়া হয়েছিল সেই ক্রমে দেখানোর জন্য
    SortOrder  integer      NOT NULL,
    CreatedAt  timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT PK_tblCourse PRIMARY KEY (CourseId),
    CONSTRAINT FK_tblCourse_tblProgram FOREIGN KEY (ProgramId) REFERENCES tblProgram (ProgramId),
    CONSTRAINT CK_tblCourse_Name CHECK (length(btrim(Name)) > 0),
    -- সর্বোচ্চ এক কোটি টাকা: অনেক course আর discount-এর গুণফলেও int উপচে যাবে না
    CONSTRAINT CK_tblCourse_Fee CHECK (Fee BETWEEN 0 AND 10000000)
);

-- একই program-এ একই নামের দুইটা course নয়। এই index ProgramId দিয়ে খোঁজাও দ্রুত করে।
CREATE UNIQUE INDEX UQ_tblCourse_ProgramId_Name ON tblCourse (ProgramId, lower(Name));
