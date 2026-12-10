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
