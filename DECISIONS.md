# DECISIONS

প্রতিটা feature-এ যা ধরে নিয়েছি ও কেন।

## F0 Scaffold
- **Postgres-এর host port 5433।** `docker-compose.yml`-এ `5433:5432`, কারণ অনেকের মেশিনে আগে থেকেই Postgres 5432-এ চলে। Container-এর ভেতরে 5432-ই; env variable `ConnectionStrings__Postgres` দিয়ে যেকোনো port দেওয়া যায়।
- **DbUp 5.0.8।** নতুন `dbup-postgresql` 7.x নিজেই Npgsql 10 চায়, যা .NET 8-এর সাথে মেলে না। তাই Npgsql 8.0.5-এর সাথে চলা 5.0.8 নিয়েছি।
- **Migration-এ advisory lock।** একাধিক instance একসাথে উঠলে একটাই migrate করে (`pg_advisory_lock`), বাকিরা অপেক্ষা করে। Database তখনো না উঠলে startup-এ ৩০ বার (২ সেকেন্ড অন্তর) চেষ্টা করে।
- **সব error `{code, message}`।** অচেনা path (404), ভুল method (405), ভুল JSON (400) ও অপ্রত্যাশিত error (500)-ও বাংলা বার্তায়, যাতে UI-তে কখনো খালি বা ইংরেজি error না আসে।
- **Frontend-এ কোথাও না ধরা error toast-এ আসে।** Error boundary render-এর error ধরে, আর `unhandledrejection` ও `error` event toast দেখায়, যাতে শুধু console-এ error না থাকে।
## F1 Branch
- **BranchNo অটো, চাইলে হাতে দেওয়া যায়।** ফাঁকা রাখলে সবচেয়ে বড় নম্বর + ১ (advisory lock-এ, তাই একসাথে অনেকে তৈরি করলেও duplicate হয় না)। Receipt-এর প্রথম ৩ digit বলে ১–৯৯৯; এর বেশি হলে 422। একবার দেওয়া নম্বর পরে বদলানোর API নেই, কারণ বদলালে পুরনো receipt-এর সাথে branch মিলবে না।
- **Branch নাম unique, বড়/ছোট হাতের অক্ষর নির্বিশেষে** (`lower(Name)` index) এবং আগে-পরে ফাঁকা বাদ দিয়ে। নাম আছে → 409। Branch মোছা বা নাম বদলের API brief-এ নেই, তাই বানাইনি।
- **Counter row branch তৈরির একই transaction-এ।** তাই counter ছাড়া branch বা branch ছাড়া counter কখনো থাকে না; F5-তে payment শুধু `UPDATE` করবে।
- **Branch নির্বাচন browser-এর localStorage-এ মনে থাকে** (login নেই বলে)। মনে রাখা branch তালিকায় না পেলে প্রথমটা নেয়।

## F2 Program ও Course
- **Redis-এ শুধু branch ও program তালিকা** (TTL ৬০ সেকেন্ড; লেখার পর key মুছে যায়)। এগুলো প্রায় বদলায় না কিন্তু প্রতি পাতায় পড়া হয়। Student, payment, due **কখনো cache হয় না**: টাকার হিসাবে পুরনো মান দেখানো বিপজ্জনক। মুছে ফেলা ও পড়ার দৌড় হলে ভুল cache সর্বোচ্চ ৬০ সেকেন্ড থাকতে পারে, TTL সেই সীমা।
- **ভর্তির সময় fee cache থেকে পড়া হবে না** (F3-তে DB থেকে, transaction-এ)। Cache শুধু তালিকা দেখানোর জন্য।
- **Redis ডাউন হলেও app চলে।** প্রতিটা Redis কাজ try/catch-এ, সংযোগ না থাকলে সরাসরি DB। Startup-এ সংযোগ সেরে রাখি (নইলে প্রথম request ৩ সেকেন্ড আটকাত); বন্ধ থাকলেও request ~০.৩ সেকেন্ডে চলে, Redis ফিরলে নিজে আবার cache শুরু করে।
- **Fee সর্বোচ্চ ১,০০,০০,০০০ (এক কোটি) টাকা, ০ চলবে।** অনেক course ও discount-এর গুণফলে `int` যেন না উপচায়। Fee ০ রাখা যায় (বিনা মূল্যের course হতে পারে)।
- **Course মোছা, নাম বদল বা program বদলের API বানাইনি** (brief-এ নেই; ভর্তি হওয়া student-এর snapshot-এ ঝামেলা এড়াতে)। শুধু fee বদল।
- **Program-এ কমপক্ষে ১টা, সর্বোচ্চ ৫০টা course।** Program ও course একই transaction-এ তৈরি, তাই আংশিক program থাকে না। Course নাম একই program-এ unique (বড়/ছোট হাত নির্বিশেষে)।

## F3 ভর্তি
- **Course-wise discount ভাগ (largest remainder)।** Brief-এ মোট discount-এর নিয়ম আছে, কিন্তু UI-তে course-wise discount-ও দেখাতে হবে। প্রতি course আলাদা round করলে যোগফল মোটের সাথে ১-২ টাকা অমিল হয় (যেমন ১০০+১০০+১০০ টাকায় ১২.৫%: প্রতিটা ১২.৫ → ১৩, যোগফল ৩৯, কিন্তু মোট ৩৭.৫ → ৩৮)। তাই মোট discount আগে `(totalFee × bp + 5000) / 10000` দিয়ে ঠিক করে, তারপর floor ভাগ দিয়ে বাকি টাকা সবচেয়ে বড় ভগ্নাংশ-বাকির course-গুলোকে ১ করে দিই (সমান হলে আগের course)। ফলে যোগফল সবসময় ঠিক মোটের সমান।
- **Course-wise discount সেভ করা হয়** (`tblStudentCourse.DiscountAmount`), পরে হিসাব করে নয়। নিয়ম পরে বদলালেও পুরনো student-এর দেখানো অঙ্ক বদলাবে না। CLAUDE.md-র তালিকায় শুধু `FeeAtAdmission` ছিল, এই বাড়তি column সেই কারণে।
- **DB-ই হিসাবের শেষ পাহারাদার:** `CHECK (TotalPayable = TotalFee - TotalDiscount)`, discount ০ থেকে fee-র মধ্যে, `DiscountBp` ০–১০০০০। App-এর কোডে ভুল থাকলেও ভুল অঙ্ক DB-তে ঢুকবে না।
- **Fee সবসময় ভর্তির transaction-এর ভেতরে DB থেকে পড়া হয়,** cache থেকে নয়। Preview-র জন্য UI cache-এর তালিকা ব্যবহার করে, তাই Save-এর পর server-এর চূড়ান্ত হিসাবই দেখানো হয়।
- **Discount সংখ্যা `decimal` হিসেবে পড়া হয়** (JSON থেকে সরাসরি, float নয়), তাই `12.55 × 100` কখনো ১২৫৪.৯৯৯… হয় না। Frontend-ও গুণ না করে লেখা থেকে অংক আলাদা করে bp বের করে।
- **মোবাইল:** বাংলাদেশি ১১ digit (`01[3-9]XXXXXXXX`)। বাংলা অঙ্ক, ফাঁকা, `-`, `+88` নিয়ে নেওয়া হয় ও `01XXXXXXXXX` রূপে সেভ হয়। **মোবাইল unique নয়:** এক জন একাধিক program-এ ভর্তি হতে পারে, ভাই-বোন একই নম্বরও দিতে পারে।
- **Student-এ ভর্তির branch সেভ হয়** (`BranchId`), কারণ branch-এর due report "ওই branch-এ ভর্তি হওয়া student" দিয়ে হবে। Payment যে branch-এ নেওয়া হোক, student-এর branch বদলায় না।
- **ভর্তিতে Idempotency-Key নেই** (শুধু payment-এ লাগবে, brief অনুযায়ী)। Double-click UI-র `useSubmit` আটকায়; তবে নেটওয়ার্ক retry-তে একই student দুইবার ঢুকতে পারে। Production-এ এখানেও key দিতাম।
- **Course যে program-এর, student সেই program-এরই হবে, এটা app যাচাই করে** (DB-র composite FK নয়), কারণ `tblCourse`-এর committed migration বদলানো যাবে না।

## F4 তালিকা ও details
- **এই feature-এ নতুন table নেই** (`tblPayment` F5-এ)। তাই এখন `totalPaid = 0`, `due = totalPayable`। `due` কোথাও সেভ হয় না, কোডে `totalPayable − totalPaid` হিসেবে বের হয়, F5-এ শুধু `totalPaid`-এর উৎস (reverse না হওয়া payment-এর যোগফল) বসবে।
- **`GET /students` পাতা ভাগ করা** (`limit` ডিফল্ট ২০, সর্বোচ্চ ১০০; `offset`) এবং `{items, total, limit, offset}` আকারে। Brief-এ "সব student" বলা আছে, কিন্তু ভর্তির মৌসুমে হাজার হাজার student একসাথে আনলে ধীর হয়। নতুন ভর্তি আগে দেখায়।
- **খোঁজা:** নাম বা মোবাইলের যেকোনো অংশ মিললেই (`ILIKE '%…%'`)। নামে বড়/ছোট হাত নির্বিশেষে। `%` ও `_` সাধারণ অক্ষর হিসেবে ধরা হয় (escape করা), তাই "100%" খুঁজলে সবাই আসে না। লেখা সংখ্যা হলে (বাংলা অঙ্ক, `+88`, ফাঁকা, `-` সহ) মোবাইলেও খোঁজে। **Production-এ লক্ষ লক্ষ student হলে** `pg_trgm` GIN index লাগবে; এখন সেটা বানাইনি কারণ extension-এর অনুমতি সব জায়গায় থাকে না, আর কয়েক হাজার সারিতে সাধারণ scan-ই যথেষ্ট দ্রুত।
- **Details-এ course-wise অঙ্ক `tblStudentCourse` থেকে** (ভর্তির সময়ের সেভ করা), `tblCourse.Fee` থেকে নয়। তাই fee বদলালে details ও তালিকা দুটোই অপরিবর্তিত থাকে (test-এ ৯৯,৯৯৯ করেও যাচাই)।
- **তালিকা সব branch-এর student দেখায়** (branch অনুযায়ী ছাঁকা নয়), কারণ brief-এ "সব student" এবং student যেকোনো branch-এর কাউন্টারে টাকা দিতে পারে। প্রতি সারিতে ভর্তির branch দেখানো হয়।
- **UI-তে খোঁজার request বাতিল হয়** (`AbortController`), আর লেখা থামার ৩৫০ms পরে খোঁজা হয়। নইলে দ্রুত লেখার সময় পুরনো উত্তর নতুনটাকে ঢেকে দিতে পারত।
- **`useSubmit`-এর bug:** আসল browser-এ test করে দেখা গেল দ্রুত দুইবার চাপলে দ্বিতীয় click lock-এ আটকে যায় কিন্তু `preventDefault()` ডাকা হয় না, ফলে browser পুরো পাতা reload করে। এখন lock-এর আগেই `preventDefault()` ডাকা হয়।

## F5 টাকা নেওয়া
- **একটাই transaction, lock-এর ক্রম সবখানে এক: আগে student row (`FOR UPDATE`), তারপর branch counter।** একই student-এর দুই payment একে একে চলে, তাই due-এর হিসাব ঠিক থাকে। ক্রম এক বলে student ও branch counter নিয়ে deadlock হয় না (২০০টা একসাথে পরীক্ষায় ০টা)। Student lock পাওয়ার পর `SUM` নতুন করে পড়া হয় (Read Committed-এ প্রতি statement নতুন snapshot), তাই আগের cashier-এর commit করা টাকা দেখা যায়।
- **Due-এর বেশি হলে 422 counter ছোঁয়ার আগেই।** ফলে ব্যর্থ payment কোনো receipt নম্বর খায় না। পরে কোনো কারণে transaction ভেঙে গেলেও counter-এর `UPDATE` rollback হয়ে নম্বর ফেরত যায়। PostgreSQL SEQUENCE ব্যবহার করিনি (rollback-এ gap হয়)। DB-র `UNIQUE(BranchId, ReceiptSeq)`, `UNIQUE(ReceiptNo)` ও `CHECK` শেষ পাহারা। Test-এর পর DB-তে সরাসরি গুনে দেখা: প্রতি branch-এ `count = max(seq) = LastSeq`, gap ০, duplicate ০।
- **Receipt = branchNo (৩ digit) + seq (৭ digit)।** Branch-এর নম্বর হয় **যে branch-এ টাকা নেওয়া হয়েছে** তার, student-এর ভর্তির branch-এর নয়। Body-তে `branchId` না থাকলে ভর্তির branch ধরা হয়। প্রতি branch-এ সর্বোচ্চ ৯৯,৯৯,৯৯৯টা receipt; ছাড়ালে 422।
- **Idempotency-Key বাধ্যতামূলক (নইলে 400),** DB-তে `UNIQUE`। একই key + একই student/amount/branch আবার এলে নতুন payment না করে আগেরটা ফেরত (200, `Idempotent-Replayed: true`)। একই key কিন্তু ভিন্ন তথ্য হলে 409 `IDEMPOTENCY_KEY_REUSED`। Key দিয়ে খোঁজা student lock-এর **পরে**, তাই একই key দিয়ে একসাথে ১০টা request এলে ঠিক ১টা তৈরি হয়, বাকি ৯টা সেটাই পায়।
- **UI-র key নীতি:** একই তথ্য আবার চাপলে একই key (retry নিরাপদ), তথ্য বদলালে বা সফল হলে নতুন key। Browser-এ পরীক্ষা: server টাকা নিয়ে ফেলেছে কিন্তু উত্তর হারিয়ে গেছে, cashier আবার চাপল, তবু ঠিক ১টা payment। 422/409 পেলে নতুন key ও পাতার সংখ্যা নতুন করে আনা (অন্য cashier হয়তো due বদলে দিয়েছে)। `crypto.randomUUID` শুধু https/localhost-এ থাকে, তাই বিকল্প generator রাখা।
- **`receivedAt` timezone ছাড়া এলে বাংলাদেশ সময় (UTC+6) ধরা হয়, server-এর timezone নয়।** `Z` বা `+06:00` থাকলে সেটাই। ভবিষ্যতের হলে 400। শুধু তারিখ (সময় ছাড়া) নিই না, কারণ দিনের কোন সময় ধরব তা অস্পষ্ট। Student ভর্তির আগের সময়ও আটকাইনি: ভর্তির entry দেরিতে হলে সেই দিনের টাকা আগের সময়ের হতেই পারে।
- **Connection pool ছোট রাখা (প্রতি instance-এ ৩০):** ২০০টা একসাথে পরীক্ষায় ডিফল্ট pool (১০০) Postgres-এর `max_connections` (১০০) ছাড়িয়ে ১৩টা request 500 (`too many clients`) দিয়েছিল, কারণ lock-এর অপেক্ষায় থাকা request-ও connection ধরে রাখে। ছোট pool-এ বাড়তি request pool-এ লাইনে দাঁড়ায় (সময়ও ৬ সেকেন্ড থেকে ১.৫ সেকেন্ডে নামল)। একাধিক instance চালালে `instance সংখ্যা × pool < max_connections` হতে হবে; connection string-এ `Maximum Pool Size=…` দিলে বদলানো যায়।
- **Busy অবস্থায় 500 নয়, 503 `SERVER_BUSY`** (বাংলা বার্তা: কাজটি হয়নি, আবার চেষ্টা করুন): `too many clients`, lock ১০ সেকেন্ডে না পাওয়া (`lock_timeout`), deadlock/serialization, আর pool ভরা। যাতে কোনো আটকে থাকা transaction সবাইকে চিরকাল আটকে না রাখে।
- **মোট জমার হিসাব একটাই জায়গায়** (`StudentSql.PaidAmount`), তালিকা, details ও payment-এর due সবাই এটাই ব্যবহার করে; F6-এ reversal বাদ দিতে শুধু এটা বদলাবে। Payment-এর `DELETE/UPDATE` আটকানোর DB trigger F6-এ (তালিকা অনুযায়ী `tblPaymentReversal`-এর সাথে)।
- **Payment-এর তালিকা নতুন আগে** (`ReceivedAt`, তারপর `ReceiptNo` অনুযায়ী)।

## F6 Reverse
- **Append-only DB trigger:** `tblPayment` ও `tblPaymentReversal`-এ UPDATE/DELETE trigger দিয়ে আটকানো। app-এ ভুল থাকলেও DB-তে payment বদলানো যায় না। `TRUNCATE` trigger আটকায় না; production-এ app-এর DB user-কে TRUNCATE অধিকার না দিয়ে সেটা সামলাতে হবে।
- **Reverse-এ lock:** আগে student row `FOR UPDATE`, lock পেয়ে আবার দেখি reverse হয়েছে কিনা, তারপর insert। branch counter লাগে না (reversal-এর আলাদা receipt নেই), তাই payment-এর সাথে lock-ক্রম একই থাকে ও deadlock হয় না। দ্বিতীয়বার চেষ্টা 409; শেষ পাহারা `UNIQUE(PaymentId)`।
- **Reverse হওয়া payment তালিকা থেকে সরে না,** কেটে কারণ ও সময় সহ দেখায় (হিসাব-পরীক্ষার জন্য)। তার receipt নম্বর আর ব্যবহার হয় না।
- **`ReversedAt` app-এর ঘড়ি (UTC) থেকে,** client থেকে নয়, যাতে report-এর দিন নিয়ে কেউ কারচুপি না করতে পারে। F7 report এই সময়ের বাংলাদেশি দিনে reversal গুনবে।
- **"মোট জমা"-র হিসাব এখনো একই জায়গায় (`StudentSql.PaidAmount`),** শুধু reverse না হওয়া payment ধরে। তাই তালিকা, details ও payment-এর due-র যাচাই একসাথে ঠিক থাকে।
- **কারণ সর্বোচ্চ ৫০০ অক্ষর,** শুধু space হলে 400।

## F7 দৈনিক collection
- **"দিন" হিসাব C#-এ নির্দিষ্ট UTC+6 offset দিয়ে** (`[00:00, পরের দিন 00:00)` → UTC ব্যবধান), server-এর local timezone কোথাও ধরা হয়নি। বাংলাদেশে DST নেই, তাই offset স্থির রাখা নিরাপদ। শুধু `YYYY-MM-DD` রূপ চলে (সময়সহ বা অসম্ভব তারিখ 400); বছর ২০০০–২১০০।
- **Payment গোনে `ReceivedAt`-এর দিনে, reversal `ReversedAt`-এর দিনে, মূল payment-এর branch-এ** (student-এর ভর্তির branch নয়)। reverse করলে পুরনো দিনের report বদলায় না, বরং reverse-এর দিনে নিট কমে (এমনকি ঋণাত্মক হতে পারে)। `ReversedAt` server-এর ঘড়ির, তাই পিছনের তারিখে reverse বসানো যায় না।
- **একই REPEATABLE READ snapshot-এ যোগফল ও তালিকা,** যাতে সংখ্যা ও সারি মেলে। যোগফল SQL aggregate থেকে; তালিকা সর্বোচ্চ ১০০০টি (বেশি হলে `listsTruncated` ও UI-তে সতর্কতা), যাতে ব্যস্ত দিনে response বিশাল না হয়।
- **Index দুটো (`006`):** `tblPayment(BranchId, ReceivedAt)` ও `tblPaymentReversal(ReversedAt)`। নতুন table নেই। ভবিষ্যতের দিন চাইলে error নয়, শূন্য report।

## F8 শক্ত করা
- **Integration test আসল Postgres-এ (mock নয়),** আলাদা `feeledger_test` database-এ (প্রতি run-এ নতুন করে তৈরি)। lock, trigger, UNIQUE, isolation — এগুলোই এই app-এর আসল নিরাপত্তা, mock করলে কিছুই প্রমাণ হয় না। তাই test চালাতে `docker compose up -d` লাগে। Redis বন্ধ থাকলেও test চলে।
- **Test কি সত্যিই বাগ ধরে, যাচাই করেছি:** payment-এর `FOR UPDATE` সরিয়ে দিলে ৩টা concurrency test ব্যর্থ হয় (due-র বেশি টাকা, একই key-তে একাধিক payment, মিশ্র দৌড়ের হিসাব)। lock ফিরিয়ে আবার সবুজ।
- **পরীক্ষা থেকে পাওয়া ত্রুটি, ঠিক করা হয়েছে:** `receivedAt` হিসেবে `12/08/2026 10:00` নিঃশব্দে ৮ ডিসেম্বর (মাস/দিন ধরে) payment বসিয়ে দিচ্ছিল। এখন শুধু ISO 8601 (`2026-12-10T14:30[:ss][Z|+06:00]`); সময়হীন তারিখ বা অস্পষ্ট রূপ 400। UI আগেও ISO-ই পাঠাত।
- **Error-case UI পরীক্ষা `frontend/e2e/error-cases.mjs`** (puppeteer-core, Chrome লাগে): server বন্ধ (৬টা পাতা), ভুল input, due-এর বেশি (পুরনো পাতা), অচেনা path/student, ভাঙা server-উত্তর (HTML 500, ভাঙা JSON, `{}`, খালি 502)। প্রথম খসড়া পুরো পাতায় বাংলা খুঁজত, কিন্তু মেনুতেই বাংলা, তাই error না দেখালেও পাস হতো। এখন শুধু মূল অংশে নির্দিষ্ট error-বার্তা খোঁজে; এতে `/report`-এর একটা ত্রুটি ধরা পড়ে (server বন্ধ হলে "branch বাছুন" দেখাত, আসল সমস্যা নয়) এবং ঠিক করা হয়েছে।
- **যা এখনো স্বয়ংক্রিয় নয়:** একাধিক app instance একসাথে চালানো (advisory lock ও row lock তত্ত্বে ঠিক, কিন্তু দুই process চালিয়ে test করিনি), আর server-এর timezone বদলে চালানো (কোডে server-local সময় কোথাও নেই, তাই test-এ বদলাইনি)।

## F9 বোনাস: Due report
- **"Branch-এর student" = যে branch-এ ভর্তি হয়েছে** (টাকা অন্য branch-এ নেওয়া হলেও due ভর্তির branch-এর)। কারণ due student-এর, payment-এর নয়। শুধু যাদের due > 0 তালিকায়; প্রতি program-এ সবচেয়ে বেশি due-র ২০০ জন (সংখ্যা ও যোগফল সবসময় সবার, window function দিয়ে এক query-তে)।
- **due আগের মতোই কোথাও জমা নেই,** প্রতিবার `StudentSql.PaidAmount` (reverse বাদ) দিয়ে বের হয়, তাই reverse করলে report-এ due ফিরে আসে। test-এ details-এর due-র সাথে মিলিয়ে দেখা।

## F9 Load test থেকে পাওয়া তথ্য
- **Throughput-এর সীমা নকশার ফল, ভুল নয়।** gap-free receipt-এর জন্য প্রতিটা payment ওই branch-এর counter row-এ `UPDATE` করে transaction শেষ পর্যন্ত আটকে রাখে, তাই এক branch-এর payment সারিতে চলে। ২-core laptop-এ (k6, API, Postgres একসাথে) ২ branch-এ ~১০৭ payment/সেকেন্ড, কোনো ব্যর্থতা ছাড়া, হিসাব নির্ভুল। PostgreSQL SEQUENCE নিলে দ্রুত হতো, কিন্তু rollback-এ gap হতো, যা brief-এর শর্তের বিরুদ্ধে।
- **প্রথম load-test খসড়ায় নিজের ভুল ছিল:** k6-তে `Intl` নেই, collection অনুরোধ আসলে চলছিলই না, ফলে প্রথম সংখ্যা বেশি ভালো দেখাত। ধরা পড়ে Debug থেকে Release-এ গিয়ে সংখ্যা কমে যাওয়ায়, তারপর কারণ খুঁজে ঠিক করা হয়। threshold পরে ২-core laptop অনুযায়ী (p95 < ১৫০০ms) রেখেছি; আসল সংখ্যা README-তে।

## সারসংক্ষেপ

### Brief-এ অস্পষ্ট ছিল, আমি যা ধরেছি
- **Student কোন branch-এর?** যে branch-এ ভর্তি। Payment যেকোনো branch-এ নেওয়া যায়, receipt সেই branch-এর; due-র report ভর্তির branch-এ।
- **Discount course-wise কীভাবে ভাগ হবে?** মোট থেকে বের করে largest-remainder-এ ভাগ, যাতে যোগফল মোটের সাথে মেলে (F3)।
- **Collection report-এ reverse কোন দিনে ও কোন branch-এ?** `ReversedAt`-এর বাংলাদেশি দিনে, মূল payment-এর branch-এ। আগের দিনের report কখনো বদলায় না (F7)।
- **`receivedAt` কোন রূপে?** শুধু ISO 8601। সময়হীন তারিখ বা `12/08/2026`-এর মতো অস্পষ্ট রূপ 400 (F8-এ test একটা ফাঁক ধরেছিল)।
- **ভর্তির আগের সময়ে payment?** আটকাইনি (ভর্তি দেরিতে entry হতে পারে)। চাইলে এক লাইনে আটকানো যায়।
- **Login নেই** বলে cashier-এর পরিচয় নেই: branch নির্বাচনই "কে নিল"-র একমাত্র চিহ্ন।

### মূল trade-off
- **Gap-free receipt বনাম throughput:** counter row lock, তাই এক branch-এ payment সারিতে (উপরে মাপা)। প্রতি branch আলাদা counter বলে branch বাড়লে সমান্তরালতা বাড়ে।
- **ছোট connection pool (৩০) ও lock timeout:** ভিড়ে অনুরোধ লাইনে দাঁড়ায় বা 503, কিন্তু Postgres-এর `too many clients` বা অনন্ত অপেক্ষা নেই।
- **Cache শুধু branch/program:** টাকার হিসাব কখনো cache হয় না; পুরনো মান দেখানোর ঝুঁকির চেয়ে কয়েক ms বেশি ভালো।
- **Due কোথাও জমা নেই,** প্রতিবার হিসাব। প্রতি student-এ payment যোগ করতে হয়; index আছে, student-প্রতি payment কম বলে সস্তা। report-এ (due, collection) সবার জন্য এই যোগ চলে, ভারী branch-এ ধীর হতে পারে।
- **Mock নয়, আসল Postgres-এ test:** ধীর ও Docker লাগে, কিন্তু lock/trigger/isolation আসলেই প্রমাণ হয়।

### Production-এ গেলে যা বদলাতাম
- **Authentication ও cashier পরিচয়:** payment ও reversal-এ "কে করল" সংরক্ষণ; এখন শুধু branch।
- **Idempotency key-র মেয়াদ ও scope:** এখন key payment-এর সাথে চিরস্থায়ী unique, কোনো user/tenant-এর সাথে বাঁধা নয়।
- **DB user-এর অধিকার ছেঁটে দেওয়া:** app-এর user-কে `TRUNCATE`/DDL না দেওয়া (trigger `TRUNCATE` আটকায় না), migration আলাদা user দিয়ে।
- **Search-এ `pg_trgm` index** (এখন `ILIKE` scan), student তালিকায় keyset pagination।
- **Report-এর জন্য read replica বা সারাংশ table:** বড় data-য় due ও collection-এর যোগ ভারী; দিনের শেষে সারাংশ বা materialized view।
- **Observability:** structured log, metrics (lock অপেক্ষা, 503 হার), health-এ Redis-এর অবস্থা, tracing।
- **Reverse-এর অনুমোদন-ধাপ** (এখন যে কেউ করতে পারে) ও audit log।
- **একাধিক instance আসলে চালিয়ে test:** তত্ত্বে row ও advisory lock যথেষ্ট, কিন্তু স্বয়ংক্রিয় test নেই।
- **Secret:** connection string ও password environment/secret manager থেকে; docker-compose-এর `postgres/postgres` শুধু local।
