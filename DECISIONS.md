# DECISIONS

Brief-এর যে জায়গাগুলো অস্পষ্ট ছিল সেখানে আমি কী ধরে নিয়েছি, কেন, কোন trade-off নিয়েছি এবং production-এ গেলে কী বদলাতাম, এই ফাইলে তা লেখা।

## সূচি
1. [সবচেয়ে গুরুত্বপূর্ণ ৫টা সিদ্ধান্ত](#১-সবচেয়ে-গুরুত্বপূর্ণ-৫টা-সিদ্ধান্ত)
2. [Brief অস্পষ্ট ছিল, আমি যা ধরেছি](#২-brief-অস্পষ্ট-ছিল-আমি-যা-ধরেছি)
3. [Trade-off](#৩-trade-off)
4. [Production-এ গেলে যা বদলাতাম](#৪-production-এ-গেলে-যা-বদলাতাম)
5. [যা স্বয়ংক্রিয়ভাবে test হয়নি](#৫-যা-স্বয়ংক্রিয়ভাবে-test-হয়নি)
6. [বিষয় ধরে বিস্তারিত](#৬-বিষয়-ধরে-বিস্তারিত)

---

## ১. সবচেয়ে গুরুত্বপূর্ণ ৫টা সিদ্ধান্ত

1. **Receipt নম্বরে gap নেই।** প্রতি branch-এর একটা counter row আছে। Payment-এর **একই transaction-এ** সেই row `UPDATE ... RETURNING` দিয়ে বাড়ে। কোনো কারণে payment ব্যর্থ হলে transaction-এর সাথে নম্বরও ফিরে যায়। PostgreSQL SEQUENCE নিইনি, কারণ rollback হলেও SEQUENCE-এর নম্বর ফেরে না, তাতে gap পড়ে।
2. **একসাথে অনেক cashier হলেও due-র বেশি টাকা ঢোকে না।** Payment নেওয়ার সময় আগে student row-তে `FOR UPDATE` লক নিই, তারপর due আবার গুনি। তাই একই student-এর দুই payment একটার পর একটা চলে।
3. **Lock-এর ক্রম সবখানে এক:** আগে student row, তারপর branch counter। ক্রম এক বলে deadlock হয় না (২০০ parallel test-এ ০টা)।
4. **Double-click বা retry-তে একটার বেশি payment হয় না।** তিন স্তর: UI-র `useSubmit` (বাটন আটকানো), `Idempotency-Key` header, আর DB-র `UNIQUE`।
5. **Payment কখনো বদলানো বা মোছা যায় না।** DB trigger এটা নিজেই আটকায়। ভুল হলে reverse করতে হয় (কারণ দিয়ে, একবারই)।

---

## ২. Brief অস্পষ্ট ছিল, আমি যা ধরেছি

**Student কোন branch-এর?**
যে branch-এ ভর্তি হয়েছে। Payment যেকোনো branch-এ নেওয়া যায় এবং receipt সেই branch-এর হয়। কিন্তু due report ভর্তির branch ধরে হয়, কারণ due student-এর, payment-এর নয়।

**Discount course-wise কীভাবে ভাগ হবে?**
Brief-এ শুধু মোট discount-এর নিয়ম আছে, কিন্তু UI-তে প্রতি course-এর discount-ও দেখাতে হয়। প্রতি course আলাদা round করলে যোগফল মোটের সাথে মেলে না। উদাহরণ: ১০০+১০০+১০০ টাকায় ১২.৫%। প্রতিটা ১২.৫ → ১৩, যোগফল ৩৯। কিন্তু মোটে ৩৭.৫ → ৩৮।
তাই আগে মোট discount বের করি: `(totalFee × bp + 5000) / 10000`। তারপর সবাইকে floor ভাগ দিয়ে বাকি টাকা সবচেয়ে বড় ভগ্নাংশওয়ালা course-গুলোকে ১ টাকা করে দিই। ফলে যোগফল সবসময় মোটের সমান।

**Collection report-এ reverse কোন দিনে ও কোন branch-এ গোনা হবে?**
`ReversedAt`-এর বাংলাদেশি দিনে, **মূল payment-এর branch-এ**। তাই পরে reverse করলেও আগের দিনের report বদলায় না; reverse-এর দিনে নিট কমে (ঋণাত্মকও হতে পারে)।

**`receivedAt` কোন রূপে নেবে?**
শুধু ISO 8601 (`2026-12-10T14:30:00+06:00`)। Timezone না থাকলে বাংলাদেশ সময় ধরি। তারিখ-মাসের অস্পষ্ট রূপ (`12/08/2026`) 400। কারণ test-এ দেখা গেছে এটা নিঃশব্দে ৮ ডিসেম্বর ধরে ভুল দিনে payment বসিয়ে দিচ্ছিল।

**ভর্তির আগের সময়ে payment নেওয়া যাবে?**
আটকাইনি। ভর্তি দেরিতে entry হলে সেই দিনের টাকা ভর্তির আগের সময়ের হতেই পারে। চাইলে এক লাইনে আটকানো যায়।

**Login নেই, তাহলে "কে টাকা নিল"?**
আলাদা পরিচয় নেই। উপরের branch নির্বাচনই একমাত্র চিহ্ন।

**মোবাইল নম্বর unique কি?**
না। এক জন একাধিক program-এ ভর্তি হতে পারে, ভাই-বোনও একই নম্বর দিতে পারে। বাংলাদেশি ১১ digit (`01[3-9]XXXXXXXX`) নেওয়া হয়; বাংলা অঙ্ক, ফাঁকা, `-`, `+88` সাফ করে সেভ হয়।

**"সব student" দেখানো মানে কী?**
তালিকা সব branch-এর student দেখায়, কারণ student যেকোনো branch-এর counter-এ টাকা দিতে পারে। তবে পাতা ভাগ করা (ডিফল্ট ২০, সর্বোচ্চ ১০০), কারণ ভর্তির মৌসুমে হাজার হাজার student একসাথে আনলে ধীর হয়।

---

## ৩. Trade-off

- **Gap-free receipt বনাম গতি।** প্রতি branch-এর counter row লক হয়, তাই এক branch-এর payment সারিতে চলে। মাপা ফল: ২-core laptop-এ, ২ branch-এ, ~১০৭ payment/সেকেন্ড, কোনো ব্যর্থতা ছাড়া। SEQUENCE নিলে দ্রুত হতো, কিন্তু gap পড়ত, যা brief-এর শর্তের বিরুদ্ধে। প্রতি branch-এর আলাদা counter বলে branch বাড়লে সমান্তরালতা বাড়ে।
- **ছোট connection pool (৩০) ও lock timeout।** ভিড়ে অনুরোধ লাইনে দাঁড়ায় বা 503 পায়। কিন্তু Postgres-এর `too many clients` বা অনন্ত অপেক্ষা হয় না।
- **Cache শুধু branch ও program তালিকা।** টাকার হিসাব (student, payment, due) কখনো cache হয় না। পুরনো অঙ্ক দেখানোর ঝুঁকির চেয়ে কয়েক ms বেশি লাগা ভালো।
- **Due কোথাও জমা রাখি না, প্রতিবার হিসাব করি।** ভুল হওয়ার সুযোগ নেই। দাম: প্রতিবার payment যোগ করতে হয়। Index আছে এবং student-প্রতি payment কম, তাই সস্তা। তবে বড় branch-এর report ধীর হতে পারে।
- **Test আসল Postgres-এ, mock নয়।** ধীর এবং Docker লাগে। কিন্তু lock, trigger ও isolation-ই এই app-এর আসল নিরাপত্তা, mock করলে এর কিছুই প্রমাণ হতো না।
- **Search-এ সাধারণ `ILIKE` scan।** কয়েক হাজার সারিতে যথেষ্ট দ্রুত। `pg_trgm` index বানাইনি কারণ extension-এর অনুমতি সব জায়গায় থাকে না।

---

## ৪. Production-এ গেলে যা বদলাতাম

- **Authentication ও cashier পরিচয়।** Payment ও reversal-এ "কে করল" সংরক্ষণ করতাম। এখন শুধু branch আছে।
- **Reverse-এর অনুমোদন-ধাপ ও audit log।** এখন যে কেউ reverse করতে পারে।
- **ভর্তিতেও Idempotency-Key।** এখন শুধু payment-এ আছে; নেটওয়ার্ক retry-তে একই student দুইবার ঢুকতে পারে।
- **Idempotency key-র মেয়াদ ও scope।** এখন key চিরস্থায়ী unique এবং কোনো user-এর সাথে বাঁধা নয়।
- **DB user-এর অধিকার ছেঁটে দেওয়া।** App-এর user-কে `TRUNCATE`/DDL না দেওয়া (trigger `TRUNCATE` আটকায় না)। Migration আলাদা user দিয়ে চালানো।
- **Search-এ `pg_trgm` index** আর student তালিকায় keyset pagination।
- **Report-এর জন্য read replica বা সারাংশ table।** বড় data-য় due ও collection-এর যোগ ভারী। দিনের শেষে সারাংশ বা materialized view রাখতাম।
- **Observability।** Structured log, metrics (lock অপেক্ষা, 503 হার), health-এ Redis-এর অবস্থা, tracing।
- **Secret।** Connection string ও password environment বা secret manager থেকে। `docker-compose`-এর `postgres/postgres` শুধু local-এর জন্য।

---

## ৫. যা স্বয়ংক্রিয়ভাবে test হয়নি

- **একাধিক app instance একসাথে চালানো।** Advisory lock ও row lock তত্ত্বে যথেষ্ট, কিন্তু দুই process চালিয়ে test করিনি।
- **Server-এর timezone বদলে চালানো।** কোডে server-local সময় কোথাও নেই, তাই আলাদা করে test করিনি।
- **Browser-এ UI-র চোখে দেখা পরীক্ষা।** UI error-case test headless Chrome-এ চলে (৪২টা check)।

---

## ৬. বিষয় ধরে বিস্তারিত

### Scaffold ও error
- **Postgres-এর host port 5433।** `docker-compose.yml`-এ `5433:5432`, কারণ অনেকের মেশিনে আগে থেকেই Postgres 5432-এ চলে। Container-এর ভেতরে 5432-ই। `ConnectionStrings__Postgres` দিয়ে যেকোনো port দেওয়া যায়।
- **DbUp 5.0.8।** নতুন `dbup-postgresql` 7.x Npgsql 10 চায়, যা .NET 8-এর সাথে মেলে না। তাই Npgsql 8.0.5-এর সাথে চলা 5.0.8 নিয়েছি।
- **Migration-এ advisory lock।** একাধিক instance একসাথে উঠলে একটাই migrate করে, বাকিরা অপেক্ষা করে। Database তখনো না উঠলে startup-এ ৩০ বার (২ সেকেন্ড অন্তর) চেষ্টা করে।
- **সব error `{code, message}` আকারে, ইংরেজিতে।** UI-র সব লেখাও ইংরেজিতে। Brief শুধু "ব্যবহারকারীর বোঝার মতো ভাষা" চায়, নির্দিষ্ট ভাষা নয়। অচেনা path (404), ভুল method (405), ভুল JSON (400) ও অপ্রত্যাশিত error (500)-ও। যাতে UI-তে কখনো খালি বা ইংরেজি error না আসে।
- **Frontend-এ না-ধরা error-ও toast-এ আসে।** Error boundary render-এর error ধরে; `unhandledrejection` ও `error` event toast দেখায়। শুধু console-এ error থাকে না।
- **Busy অবস্থায় 500 নয়, 503 `SERVER_BUSY`।** কারণগুলো: `too many clients`, lock ১০ সেকেন্ডে না পাওয়া (`lock_timeout`), deadlock বা serialization, pool ভরা। কোনো আটকে থাকা transaction যেন সবাইকে চিরকাল আটকে না রাখে।

### Branch
- **BranchNo অটো, চাইলে হাতে দেওয়া যায়।** ফাঁকা রাখলে সবচেয়ে বড় নম্বর + ১ (advisory lock-এ, তাই একসাথে অনেকে বানালেও duplicate হয় না)। Receipt-এর প্রথম ৩ digit বলে ১–৯৯৯; এর বেশি হলে 422।
- **একবার দেওয়া নম্বর বদলানো যায় না।** বদলালে পুরনো receipt-এর সাথে branch মিলবে না।
- **Branch-এর নাম unique,** বড়/ছোট হাত ও আগে-পরের ফাঁকা বাদ দিয়ে। নাম আছে → 409। Branch মোছা বা নাম বদলের API brief-এ নেই, তাই বানাইনি।
- **Counter row branch তৈরির একই transaction-এ।** তাই counter ছাড়া branch বা branch ছাড়া counter থাকে না।
- **Branch নির্বাচন browser-এর localStorage-এ মনে থাকে** (login নেই বলে)। মনে রাখা branch তালিকায় না পেলে প্রথমটা নেয়।

### Program ও Course
- **Redis-এ শুধু branch ও program তালিকা** (TTL ৬০ সেকেন্ড; লেখার পর key মুছে যায়)। এগুলো প্রায় বদলায় না কিন্তু প্রতি পাতায় পড়া হয়। মুছে ফেলা ও পড়ার দৌড় হলে ভুল cache সর্বোচ্চ ৬০ সেকেন্ড থাকতে পারে।
- **ভর্তির সময় fee cache থেকে পড়া হয় না,** সরাসরি DB থেকে, transaction-এ।
- **Redis ডাউন হলেও app চলে।** প্রতিটা Redis কাজ try/catch-এ; সংযোগ না থাকলে সরাসরি DB। Startup-এ সংযোগ সেরে রাখি (নইলে প্রথম request ৩ সেকেন্ড আটকাত)। Redis ফিরলে নিজে আবার cache শুরু হয়।
- **Fee সর্বোচ্চ ১,০০,০০,০০০ (এক কোটি) টাকা, ০ চলবে।** অনেক course ও discount-এর গুণফলে `int` যেন না উপচায়। বিনা মূল্যের course-ও হতে পারে।
- **Course মোছা, নাম বদল বা program বদলের API নেই** (brief-এ নেই, আর ভর্তি হওয়া student-এর snapshot-এ ঝামেলা এড়াতে)। শুধু fee বদল।
- **Program-এ কমপক্ষে ১টা, সর্বোচ্চ ৫০টা course।** Program ও course একই transaction-এ তৈরি, তাই আংশিক program থাকে না। Course-এর নাম একই program-এ unique।

### ভর্তি
- **Course-wise discount সেভ করা হয়** (`tblStudentCourse.DiscountAmount`), পরে হিসাব করে নয়। নিয়ম পরে বদলালেও পুরনো student-এর অঙ্ক বদলায় না।
- **DB-ই হিসাবের শেষ পাহারাদার:** `CHECK (TotalPayable = TotalFee - TotalDiscount)`, discount ০ থেকে fee-র মধ্যে, `DiscountBp` ০–১০০০০। App-এর কোডে ভুল থাকলেও ভুল অঙ্ক DB-তে ঢোকে না।
- **Preview ও চূড়ান্ত হিসাব আলাদা।** Preview-র জন্য UI cache-এর তালিকা ব্যবহার করে। Save-এর পর server-এর চূড়ান্ত হিসাবই দেখানো হয়।
- **Discount `decimal` হিসেবে পড়া হয়,** float নয়। তাই `12.55 × 100` কখনো ১২৫৪.৯৯৯… হয় না। Frontend-ও গুণ না করে লেখা থেকে অংক আলাদা করে bp বের করে।
- **Student-এ ভর্তির branch সেভ হয়** (`BranchId`)। Payment যে branch-এ নেওয়া হোক, এটা বদলায় না।
- **Course যে program-এর, student সেই program-এরই হবে, এটা app যাচাই করে।** DB-র composite foreign key দিয়ে নয়, কারণ আগে commit হওয়া `tblCourse` migration বদলানো যায় না।

### তালিকা ও details
- **`due` কোথাও সেভ হয় না।** কোডে `totalPayable − totalPaid` হিসেবে বের হয়।
- **Details-এ course-wise অঙ্ক `tblStudentCourse` থেকে** (ভর্তির সময়ের সেভ করা), `tblCourse.Fee` থেকে নয়। তাই fee বদলালেও details ও তালিকা অপরিবর্তিত। Test-এ fee ৯৯,৯৯৯ করেও যাচাই করা হয়েছে।
- **`GET /students` উত্তরের আকার** `{items, total, limit, offset}`। নতুন ভর্তি আগে দেখায়।
- **খোঁজা:** নাম বা মোবাইলের যেকোনো অংশ মিললে (`ILIKE '%…%'`)। নামে বড়/ছোট হাত নির্বিশেষে। `%` ও `_` সাধারণ অক্ষর হিসেবে ধরা হয় (escape করা), তাই "100%" খুঁজলে সবাই আসে না। লেখা সংখ্যা হলে (বাংলা অঙ্ক, `+88`, `-` সহ) মোবাইলেও খোঁজে।
- **UI-তে লেখা থামার ৩৫০ms পরে খোঁজা হয়,** আর পুরনো request বাতিল হয় (`AbortController`)। নইলে দ্রুত লেখার সময় পুরনো উত্তর নতুনটাকে ঢেকে দিতে পারত।
- **`useSubmit`-এর একটা bug ধরা পড়েছিল।** আসল browser-এ দ্রুত দুইবার চাপলে দ্বিতীয় click lock-এ আটকে যেত কিন্তু `preventDefault()` ডাকা হতো না, ফলে browser পুরো পাতা reload করত। এখন lock-এর আগেই `preventDefault()` ডাকা হয়।

### টাকা নেওয়া
- **Student lock পাওয়ার পর `SUM` নতুন করে পড়া হয়।** Read Committed-এ প্রতি statement নতুন snapshot দেখে, তাই আগের cashier-এর commit করা টাকা দেখা যায়।
- **Due-র বেশি হলে 422 দেওয়া হয় counter ছোঁয়ার আগেই।** ফলে ব্যর্থ payment কোনো receipt নম্বর খায় না। DB-র `UNIQUE(BranchId, ReceiptSeq)`, `UNIQUE(ReceiptNo)` ও `CHECK` শেষ পাহারা। Test-এর পর DB-তে সরাসরি গুনে দেখা: প্রতি branch-এ `count = max(seq) = LastSeq`, gap ০, duplicate ০।
- **Receipt = branchNo (৩ digit) + seq (৭ digit)।** Branch-এর নম্বর হয় **যে branch-এ টাকা নেওয়া হয়েছে** তার। Body-তে `branchId` না থাকলে ভর্তির branch ধরা হয়। প্রতি branch-এ সর্বোচ্চ ৯৯,৯৯,৯৯৯টা receipt; ছাড়ালে 422।
- **Idempotency-Key বাধ্যতামূলক (নইলে 400),** DB-তে `UNIQUE`।
  - একই key ও একই student/amount/branch আবার এলে নতুন payment হয় না, আগেরটা ফেরত আসে (200, `Idempotent-Replayed: true`)।
  - একই key কিন্তু ভিন্ন তথ্য হলে 409 `IDEMPOTENCY_KEY_REUSED`।
  - Key দিয়ে খোঁজা হয় student lock-এর **পরে**, তাই একই key দিয়ে একসাথে ১০টা request এলে ঠিক ১টা তৈরি হয়, বাকি ৯টা সেটাই পায়।
- **UI-র key নীতি:** একই তথ্য আবার চাপলে একই key (retry নিরাপদ); তথ্য বদলালে বা সফল হলে নতুন key। Browser-এ পরীক্ষা: server টাকা নিয়ে ফেলেছে কিন্তু উত্তর হারিয়ে গেছে, cashier আবার চাপল, তবু ঠিক ১টা payment। 422/409 পেলে নতুন key ও পাতার সংখ্যা নতুন করে আনা হয় (অন্য cashier হয়তো due বদলে দিয়েছে)। `crypto.randomUUID` শুধু https/localhost-এ থাকে, তাই বিকল্প generator আছে।
- **`receivedAt` ভবিষ্যতের হলে 400।** শুধু তারিখ (সময় ছাড়া) নিই না, কারণ দিনের কোন সময় ধরব তা অস্পষ্ট।
- **Connection pool প্রতি instance-এ ৩০।** ২০০টা একসাথে পরীক্ষায় ডিফল্ট pool (১০০) Postgres-এর `max_connections` (১০০) ছাড়িয়ে ১৩টা request-এ 500 (`too many clients`) এনেছিল, কারণ lock-এর অপেক্ষায় থাকা request-ও connection ধরে রাখে। ছোট pool-এ বাড়তি request pool-এ লাইনে দাঁড়ায়; সময়ও ৬ সেকেন্ড থেকে ১.৫ সেকেন্ডে নামল। একাধিক instance চালালে `instance সংখ্যা × pool < max_connections` হতে হবে। Connection string-এ `Maximum Pool Size=…` দিয়ে বদলানো যায়।
- **মোট জমার হিসাব একটাই জায়গায়** (`StudentSql.PaidAmount`): তালিকা, details, payment-এর due ও due report সবাই এটাই ব্যবহার করে। Reverse না হওয়া payment-ই ধরা হয়, তাই reverse করলে সব জায়গায় একসাথে ঠিক হয়।
- **Payment তালিকা নতুন আগে** (`ReceivedAt`, তারপর `ReceiptNo` অনুযায়ী)।

### Reverse
- **Append-only trigger:** `tblPayment` ও `tblPaymentReversal`-এ `UPDATE`/`DELETE` DB নিজেই আটকায়। `TRUNCATE` আটকায় না; production-এ app-এর DB user-কে সেই অধিকার না দিয়ে সামলাতে হবে।
- **Reverse-এ lock:** আগে student row `FOR UPDATE`; lock পেয়ে আবার দেখি reverse হয়েছে কিনা; তারপর insert। Branch counter লাগে না (reversal-এর আলাদা receipt নেই), তাই payment-এর সাথে lock-ক্রম একই থাকে ও deadlock হয় না। দ্বিতীয়বার চেষ্টা 409; শেষ পাহারা `UNIQUE(PaymentId)`।
- **Reverse হওয়া payment তালিকা থেকে সরে না।** কেটে কারণ ও সময় সহ দেখায় (হিসাব-পরীক্ষার জন্য)। তার receipt নম্বর আর ব্যবহার হয় না।
- **`ReversedAt` server-এর ঘড়ির (UTC),** client-এর নয়। যাতে report-এর দিন নিয়ে কেউ কারচুপি করতে না পারে এবং পিছনের তারিখে reverse বসানো না যায়।
- **কারণ সর্বোচ্চ ৫০০ অক্ষর,** শুধু space হলে 400।

### দৈনিক collection report
- **"দিন" হিসাব C#-এ স্থির UTC+6 offset দিয়ে** (`[00:00, পরের দিন 00:00)`), server-এর timezone কোথাও ধরা হয়নি। বাংলাদেশে DST নেই, তাই স্থির offset নিরাপদ।
- **তারিখ শুধু `YYYY-MM-DD`।** সময়সহ বা অসম্ভব তারিখ 400; বছর ২০০০–২১০০। ভবিষ্যতের দিন চাইলে error নয়, শূন্য report।
- **যোগফল ও তালিকা একই REPEATABLE READ snapshot-এ,** যাতে সংখ্যা ও সারি মেলে। তালিকা সর্বোচ্চ ১০০০টি (বেশি হলে `listsTruncated` ও UI-তে সতর্কতা)। যোগফল সবসময় সব লেনদেনের।
- **দুটো index (`006`):** `tblPayment(BranchId, ReceivedAt)` ও `tblPaymentReversal(ReversedAt)`।

### Due report (বোনাস)
- **"Branch-এর student" = যে branch-এ ভর্তি হয়েছে,** টাকা অন্য branch-এ নেওয়া হলেও।
- **শুধু যাদের due > ০ তারা তালিকায়।** প্রতি program-এ সবচেয়ে বেশি due-র ২০০ জন দেখায়; সংখ্যা ও যোগফল সবসময় সবার (window function দিয়ে এক query-তে)।
- **Due জমা নেই,** প্রতিবার `StudentSql.PaidAmount` দিয়ে বের হয়। তাই reverse করলে report-এ due ফিরে আসে। Test-এ details-এর due-র সাথে মিলিয়ে দেখা হয়েছে।

### Dashboard (অতিরিক্ত)
- **Brief-এর বাইরে একটা বাড়তি `GET /dashboard`।** Home পাতায় এক নজরে হিসাব দেখানোর জন্য। বাকি ১১টা API-র কোনো বদল নেই।
- **কোনো সংখ্যা জমা রাখা হয় না।** due = totalPayable − (reverse না হওয়া payment), প্রতিবার database থেকে; তাই due report আর student details-এর সাথে সবসময় মেলে। সব সংখ্যা একই REPEATABLE READ snapshot-এ।
- **"আজ" = বাংলাদেশের আজ** (UTC+6), collection report-এর একই নিয়ম: payment `ReceivedAt`-এর দিনে, reversal `ReversedAt`-এর দিনে।
- **Branch-তালিকায় সবচেয়ে বেশি due-র ১০টা branch,** UI-তে। ওপরের যোগফল সবসময় সব branch-এর।

### Test ও load test
- **Test সত্যিই বাগ ধরে কিনা যাচাই করেছি।** Payment-এর `FOR UPDATE` সরিয়ে দিলে ৩টা concurrency test ব্যর্থ হয় (due-র বেশি টাকা, একই key-তে একাধিক payment, মিশ্র দৌড়ের হিসাব)। Lock ফিরিয়ে আবার সবুজ।
- **Test আলাদা `feeledger_test` database-এ,** প্রতি run-এ নতুন করে তৈরি। Redis বন্ধ থাকলেও test চলে।
- **UI error-case test (`frontend/e2e/error-cases.mjs`)** puppeteer-core দিয়ে: server বন্ধ (৬টা পাতা), ভুল input, due-এর বেশি, অচেনা path/student, ভাঙা server-উত্তর (HTML 500, ভাঙা JSON, `{}`, খালি 502)।
  - প্রথম খসড়া পুরো পাতায় বাংলা খুঁজত, কিন্তু মেনুতেই বাংলা থাকায় error না দেখালেও পাস হতো। এখন শুধু মূল অংশে নির্দিষ্ট error-বার্তা খোঁজে।
  - এতে `/report`-এর একটা ত্রুটি ধরা পড়েছে (server বন্ধ হলে আসল সমস্যার বদলে "branch বাছুন" দেখাত) এবং ঠিক করা হয়েছে।
- **Load test-এর প্রথম খসড়ায় আমার ভুল ছিল।** k6-তে `Intl` নেই, collection অনুরোধ আসলে চলছিলই না, তাই প্রথম সংখ্যা বেশি ভালো দেখাত। Debug থেকে Release-এ গিয়ে সংখ্যা কমে যাওয়ায় ধরা পড়ে, তারপর কারণ খুঁজে ঠিক করেছি। Threshold ২-core laptop অনুযায়ী (p95 < ১৫০০ms) রেখেছি। আসল সংখ্যা README-তে।

### Controller-ভিত্তিক Web API
- **API Controller দিয়ে লেখা** (`Controllers/*Controller.cs`), প্রতিটা বিষয়ের একটা করে (Branches, Programs, Students, Payments, Reversals, Collections, Dues)।
- **তিন স্তর: `Controllers` → `BusinessLayer` → `Models`।** Controller শুধু request নেয় ও `Ok`/`Created` ফেরত দেয়। সব লজিক `BusinessLayer/*Service.cs`-এ। request ও response-এর class `Models/`-এ। Controller-এর দরকারি তথ্য (যেমন `Idempotency-Key` header) Service-কে সরাসরি দেওয়া হয়।
- **`[ApiController]` ব্যবহার করিনি।** ওটা ভুল input-এ নিজের ইংরেজি ProblemDetails 400 দেয়, যা "সব error `{code, message}` আকারে ও বোঝার মতো ভাষায়" নিয়ম ভাঙে। তাই একটা global `ModelStateFilter` ভাঙা JSON, ভুল ধরনের মান ও ভুল query-তে ইংরেজি `INVALID_REQUEST` (400) দেয়।
