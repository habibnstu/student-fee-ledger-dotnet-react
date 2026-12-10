# Student Fee ও Due Ledger

একটা প্রশিক্ষণ প্রতিষ্ঠানের student-এর **fee, payment, reverse, দৈনিক collection ও due-র হিসাব**। Login নেই; উপরের dropdown থেকে branch বেছে নিলে টাকা সেই branch-এর নামে নেওয়া হয়।

**Stack**
- **Backend:** ASP.NET Core Web API (.NET 8, Controller), Dapper, Npgsql, DbUp (migration)
- **Database:** PostgreSQL 16
- **Cache:** Redis 7 (শুধু branch ও program তালিকা; ডাউন হলেও app চলে)
- **Frontend:** React 18, Vite, react-router-dom, plain JSX

## সূচি
- [মূল বৈশিষ্ট্য](#মূল-বৈশিষ্ট্য)
- [দ্রুত শুরু](#দ্রুত-শুরু)
- [প্রথমবার ব্যবহারের ক্রম](#প্রথমবার-ব্যবহারের-ক্রম)
- [Test চালানো](#test-চালানো)
- [Load test](#load-test-k6)
- [Environment variable](#environment-variable)
- [API](#api)
- [নকশার সিদ্ধান্ত](#নকশার-মূল-সিদ্ধান্ত)
- [Folder কাঠামো](#folder-কাঠামো)
- [সমস্যা হলে](#সমস্যা-হলে)

## মূল বৈশিষ্ট্য

- **Branch, program ও course** তৈরি; course-এর fee বদলালেও পুরনো student-এর হিসাব অপরিবর্তিত থাকে (ভর্তির সময় fee-র কপি রাখা হয়)।
- **ভর্তি:** discount % (সর্বোচ্চ ২ দশমিক ঘর) দিলে live preview দেখায়; হিসাব পূর্ণসংখ্যায়, ঠিক .৫ হলে উপরে (৮৭.৫ → ৮৮)।
- **Student তালিকা ও details:** নাম বা মোবাইলের যেকোনো অংশ দিয়ে খোঁজা, জমা ও due সহ।
- **টাকা নেওয়া:** ১০ digit receipt নম্বর (branch নম্বর + ক্রমিক), due-র বেশি নেওয়া যায় না, double-click বা retry-তে একটার বেশি payment হয় না।
- **Reverse:** কারণ বাধ্যতামূলক, একটা payment একবারই। Payment কখনো মোছা বা বদলানো যায় না (DB trigger পর্যন্ত)।
- **দৈনিক collection report:** বাংলাদেশের দিন (UTC+6) অনুযায়ী; পরে reverse হলেও আগের দিনের report বদলায় না।
- **Due report (বোনাস):** branch-এর বাকি টাকা, program অনুযায়ী ভাগ করে।
- **UI:** সব বার্তা ও error ইংরেজিতে, সব তারিখ-সময় `Asia/Dhaka` সময়ে; server বন্ধ থাকলেও blank page নয়।


### যা দরকার

- **Docker** (Desktop বা Engine) ও `docker compose`: Postgres ও Redis চালাতে
- **.NET SDK 8** বা তার নতুন (target `net8.0`): backend ও test
- **Node.js 18+** (npm): frontend

### চালানোর ধাপ

তিনটা আলাদা terminal, repo-র root থেকে।

```bash
# ১. Postgres (localhost:5433) ও Redis (localhost:6379) চালু
docker compose up -d

# ২. Backend → http://localhost:8080   (Swagger: http://localhost:8080/swagger)
cd backend/src/FeeLedger.Api
dotnet run

# ৩. Frontend → http://localhost:5173
cd frontend
npm install
npm run dev
```

প্রথমবার backend চালু হলে database migration নিজে চলে (DbUp, advisory lock সহ); হাতে কিছু করতে হয় না। এরপর browser-এ <http://localhost:5173> খুলুন।

> Postgres-এর host port **5433** (5432 নয়), যাতে মেশিনে আগে থেকে থাকা Postgres-এর সাথে সংঘাত না হয়।

### চালু হয়েছে কিনা দেখুন
- <http://localhost:8080/health> → `200` (server ও database ঠিক আছে)।
- <http://localhost:5173> → হোম পাতায় সবুজ বার্তা: "সার্ভার ও database ঠিকভাবে চলছে।"

## প্রথমবার ব্যবহারের ক্রম

1. **Setup:** একটা branch তৈরি করুন (যেমন "ঢাকা"), তারপর একটা program ও তার course-সহ fee।
2. **ভর্তি:** student-এর নাম, মোবাইল, program, course ও discount দিন। টিক দেওয়ার সাথে সাথে হিসাব দেখা যায়।
3. **Student তালিকা → নাম চাপুন:** details পাতায় "টাকা নাও" form, payment তালিকা ও "Reverse" বাটন।
4. **Collection:** তারিখ বেছে সেই দিনের payment ও reverse (বাংলাদেশের দিন)।
5. **Due report:** branch-এর বাকি টাকা, program অনুযায়ী।

## Test চালানো

### Backend integration test (৫৬টা)

Postgres চালু থাকতে হবে (`docker compose up -d`)। Test আলাদা `feeledger_test` database প্রতিবার নতুন করে বানায়, আপনার সাধারণ data ছোঁয় না। Test আসল Postgres-এ চলে (mock নয়), কারণ lock, trigger ও UNIQUE-ই এই app-এর আসল নিরাপত্তা।

```bash
cd backend
dotnet test tests/FeeLedger.Tests
```

যা পরীক্ষা হয়:

- **হিসাব:** discount rounding (৮৭.৫ → ৮৮ সহ), course-wise ভাগের যোগফল, fee snapshot।
- **নিয়ম:** due-র বেশি → 422, দ্বিতীয় reverse → 409, ভবিষ্যতের `receivedAt` → 400।
- **Receipt:** প্রতি branch-এ gap ও duplicate নেই, ব্যর্থ payment-এও না।
- **সময়:** বাংলাদেশ দিনের সীমানা (`23:59:59+06:00` / `00:00:00+06:00`)।
- **Concurrency:** **২০০ parallel payment**, একই Idempotency-Key-তে ২০০ অনুরোধে ১টা payment, payment ও reverse মিশিয়ে চালালে deadlock নেই।
- **সহনশীলতা:** Redis ডাউন, DB trigger (payment মোছা/বদলানো যায় না)।

Postgres-এর admin connection অন্য হলে:
`TEST_POSTGRES_ADMIN="Host=...;Port=...;Database=postgres;Username=...;Password=..."`

### UI error-case test (৪২টা check)

Backend ও frontend চালু রেখে (Chrome লাগে):

```bash
cd frontend
npm install
npm run e2e
```

server বন্ধ, ভুল input, due-এর বেশি, অচেনা পাতা, ভাঙা server-উত্তর: সব ক্ষেত্রে স্ক্রিনে বোঝার মতো ইংরেজি বার্তা আছে কিনা (blank page নয়) দেখে। Chrome অন্য জায়গায় থাকলে `CHROME_PATH` দিন। এটা চালু database-এ `E2E-` নামে নিজের data বানায়।

### Redis ডাউন হাতে দেখা

`docker stop feeledger-redis` চালিয়ে backend আবার চালু করুন। সব কাজ চলবে (শুধু branch/program তালিকা cache হবে না)। `docker start feeledger-redis` দিলে cache ফেরে।

## Load test (k6)

`loadtest/payments.k6.js`: ১০০ student, ২ branch, ০→৬০ virtual user, ৭৫ সেকেন্ড। মিশ্রণ: ৬৫% payment (৮% ক্ষেত্রে একই key-তে retry), বাকিটা student তালিকা, details, collection report ও due report।

```bash
# ১. Backend-কে সব interface-এ চালান (Docker-এর ভেতরের k6 পৌঁছাতে পারবে বলে), Release build-এ
cd backend/src/FeeLedger.Api
ASPNETCORE_URLS=http://0.0.0.0:8080 dotnet run -c Release
#    (PowerShell: $env:ASPNETCORE_URLS="http://0.0.0.0:8080"; dotnet run -c Release)

# ২. আরেকটা terminal, repo-র root থেকে (মেশিনে k6 থাকলে: k6 run loadtest/payments.k6.js)
docker run --rm -i -v "$PWD/loadtest:/scripts" -e BASE_URL=http://host.docker.internal:8080 grafana/k6 run /scripts/payments.k6.js
#    শুধু payment চাপ দিতে: ... -e MIX=writes ...

# ৩. পরে হিসাব ঠিক আছে কিনা (কোনো সারি আসা মানে গোলমাল; তিনটা query-র প্রথম দুটো খালি হওয়ার কথা)
docker exec -i feeledger-postgres psql -U postgres -d feeledger < loadtest/verify.sql
```

### ফলাফল

**মেশিন:** Intel i7-6600U, ২ core / ৪ thread, laptop। k6, backend (Release) ও Postgres/Redis (Docker) **সব একই মেশিনে**, তাই সংখ্যাগুলো সাধারণ server-এর চেয়ে বেশ ধীর। এগুলো আপেক্ষিক তুলনার জন্য, পরম ক্ষমতার দাবি নয়।

**শুধু payment (`MIX=writes`)**
- তৈরি হওয়া payment: ৮,২৮৬ (**১০৭/সেকেন্ড**)
- ব্যর্থ বা অপ্রত্যাশিত status: **০**
- payment latency (গড় / p95 / সর্বোচ্চ): ৩১২ms / ৮৬৫ms / ২.৫s
- একই key-তে retry (নতুন payment হয়নি): ৬৭৯

**মিশ্র**
- তৈরি হওয়া payment: ৬,১১৫ (৭৯/সেকেন্ড)
- ব্যর্থ বা অপ্রত্যাশিত status: **০**
- payment latency (গড় / p95 / সর্বোচ্চ): ৩৬০ms / ১.০৮s / ৩.৮s
- collection report p95: ৪২১ms
- due report p95: ৩৩২ms
- student তালিকা / details p95: ২৪৩ms / ২৪৬ms
- একই key-তে retry (নতুন payment হয়নি): ৪৫৩

**Run-এর পর `verify.sql`:** দুই ক্ষেত্রেই প্রতি branch-এ receipt ১..N gap ও duplicate ছাড়া এবং counter-এর সাথে মেলে; কোনো student due-র বেশি দেয়নি; payment সংখ্যা = আলাদা Idempotency-Key সংখ্যা (retry-তে কিছু দুইবার বসেনি)।

**কেন এই গতি:** প্রতি branch-এর receipt নম্বর gap ছাড়া রাখতে প্রতিটা payment ওই branch-এর counter row-এ `UPDATE` করে এবং transaction শেষ হওয়া পর্যন্ত row আটকে রাখে। তাই এক branch-এর payment সারিতে চলে; এটা ইচ্ছাকৃত trade-off (দেখুন [DECISIONS.md](DECISIONS.md))। এই test-এ ২টা branch, তাই ২টা সারি; বেশি branch থাকলে সমান্তরালতা বাড়ে। Connection pool ৩০-এ বাঁধা, তাই ভিড়ে অনুরোধ pool-এ লাইনে দাঁড়ায় এবং Postgres-এর `too many clients` ঘটে না।

> Load test চালালে database-এ `LT-` নামে data জমে। পরিষ্কার করতে: `docker compose down -v` (**সব data মুছে যায়**)।

## Environment variable

`.env.example` দেখুন। ডিফল্ট মান docker-compose-এর সাথে মিলে, তাই সাধারণ চালানোয় কিছু দিতে হয় না।

- **`ConnectionStrings__Postgres`:** PostgreSQL connection। ডিফল্ট `Host=localhost;Port=5433;Database=feeledger;Username=postgres;Password=postgres`
- **`Redis__ConnectionString`:** Redis connection (খালি বা ডাউন হলেও app চলে)। ডিফল্ট `localhost:6379,abortConnect=false`
- **`Cors__Origins`:** frontend-এর origin (কমা দিয়ে আলাদা)। ডিফল্ট `http://localhost:5173`
- **`ASPNETCORE_URLS`:** backend-এর address। ডিফল্ট `http://localhost:8080`
- **`VITE_API_URL`:** frontend থেকে backend-এর URL। ডিফল্ট `http://localhost:8080`
- **`TEST_POSTGRES_ADMIN`:** integration test-এর admin connection। ডিফল্ট docker-compose-এর মান
- **`CHROME_PATH`, `APP_URL`, `API_URL`:** UI test। ডিফল্ট Chrome ও localhost

Connection string-এ `Maximum Pool Size=…` না দিলে প্রতি instance-এ ৩০। একাধিক instance চালালে (instance সংখ্যা × pool) Postgres-এর `max_connections`-এর (ডিফল্ট ১০০) নিচে রাখুন। Migration একসাথে অনেক instance উঠলেও একটাই চালায় (advisory lock)।

## API

Swagger: <http://localhost:8080/swagger>

- **`POST /branches`, `GET /branches`:** branch তৈরি (receipt counter সহ), তালিকা।
- **`POST /programs`, `GET /programs`:** program ও course তৈরি, তালিকা।
- **`PATCH /courses/{courseId}`:** course-এর fee বদল (পুরনো student অপরিবর্তিত)।
- **`POST /students`:** ভর্তি। body: `name, mobile, branchId, programId, courseIds[], discountPercent`।
- **`GET /students?q=&limit=&offset=`:** নাম/মোবাইল খোঁজা, due সহ।
- **`GET /students/{studentId}`:** details: course-wise হিসাব, payment তালিকা (reverse সহ)।
- **`POST /students/{studentId}/payments`:** টাকা নেওয়া। header **`Idempotency-Key` বাধ্যতামূলক**; body `amount`, ঐচ্ছিক `receivedAt` (ISO 8601, ভবিষ্যতের নয়), `branchId`।
- **`POST /payments/{paymentId}/reversal`:** body `reason` (বাধ্যতামূলক); একবারই।
- **`GET /branches/{branchId}/collections?date=YYYY-MM-DD`:** বাংলাদেশের দিনের payment ও reverse, নিট।
- **`GET /branches/{branchId}/dues`:** (বোনাস) program অনুযায়ী due report।
- **`GET /dashboard`:** (অতিরিক্ত) Home পাতার সারসংক্ষেপ: branch/program/course/student-এর সংখ্যা, মোট payable, জমা, due, আজকের collection ও branch অনুযায়ী ভাগ।
- **`GET /health`:** server ও database-এর অবস্থা।

### Error-এর আকার

সব error এই আকারে, বার্তা ইংরেজিতে:

```json
{ "code": "ALREADY_REVERSED", "message": "This payment has already been reversed. A payment can be reversed only once." }
```

- **`400`:** ভুল input (খালি নাম, ভুল তারিখ, ভবিষ্যতের `receivedAt`, `Idempotency-Key` নেই)।
- **`404`:** branch, student বা payment পাওয়া যায়নি।
- **`409`:** দ্বিতীয়বার reverse; নাম আগে থেকে আছে; একই key-তে ভিন্ন তথ্য।
- **`422`:** টাকা due-এর বেশি।
- **`503`:** database নেই বা অতি ব্যস্ত (আবার চেষ্টা করলে হয়)।

### উদাহরণ: টাকা নেওয়া

```bash
curl -X POST http://localhost:8080/students/<studentId>/payments \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: 6f1c1d52-0b1e-4c53-9d0e-3b1f2a9c7e10" \
  -d '{ "amount": 3000, "receivedAt": "2026-12-10T14:30:00+06:00" }'
```

একই `Idempotency-Key`-তে আবার পাঠালে নতুন payment হয় না, আগেরটাই ফেরত আসে।

## নকশার মূল সিদ্ধান্ত

বিস্তারিত ও যুক্তি [DECISIONS.md](DECISIONS.md)-এ। সংক্ষেপে:

- **Receipt-এ gap নেই:** Branch-এর counter row `UPDATE … RETURNING` দিয়ে বাড়ে, payment-এর **একই transaction-এ**। PostgreSQL SEQUENCE নয়, কারণ rollback-এ gap হয়।
- **একসাথে অনেক cashier:** Student row `FOR UPDATE` লক করে due আবার গোনা হয়, তাই due-র বেশি টাকা কখনো ঢোকে না।
- **Deadlock নেই:** লকের ক্রম সবখানে এক: আগে student row, তারপর branch counter।
- **Double-click ও retry:** UI-তে `useSubmit` (ref lock) + `Idempotency-Key` header + DB `UNIQUE`।
- **Payment বদলানো যায় না:** DB trigger `UPDATE`/`DELETE` আটকায়; ভুল হলে reverse (`UNIQUE(PaymentId)`)।
- **Due আলাদা জমা নেই:** প্রতিবার `TotalPayable − (reverse না হওয়া payment-এর যোগফল)`।
- **বাংলাদেশের দিন:** `[00:00, পরের দিন 00:00)` UTC+6, C#-এ স্থির; server-এর timezone কোথাও ধরা হয়নি।
- **Cache:** শুধু branch ও program তালিকা; টাকার কোনো হিসাব cache হয় না।

## Folder কাঠামো

```
backend/src/FeeLedger.Api/       API
  Controllers/                   শুধু request নেয় ও উত্তর ফেরত দেয়
  BusinessLayer/                 সব লজিক (SQL, lock, transaction, হিসাব)
  Models/                        request ও response-এর class
  Infrastructure/                error middleware, Redis cache, migration চালানো
  db/                            migration .sql ফাইল (dll-এ embed)
backend/tests/FeeLedger.Tests/   integration test
frontend/                        React app (src/…), e2e/ UI test
loadtest/                        k6 script ও verify.sql
docker-compose.yml               Postgres 16 + Redis 7
DECISIONS.md                     কী ধরে নিয়েছি, trade-off, production-এ কী বদলাতাম
AI_USAGE.md                      AI tool-এর ব্যবহার
```

Migration ফাইল `001`–`006`: branch, program/course, student, payment, reversal + trigger, report index। একবার commit হওয়া migration বদলানো হয়নি, নতুন ফাইল যোগ হয়েছে।

## সমস্যা হলে

- **`Failed to connect to 127.0.0.1:5433`:** Docker চালু নেই। `docker compose up -d` দিন।
- **`5433` বা `6379` port দখল:** `docker-compose.yml`-এর port বদলে `ConnectionStrings__Postgres` / `Redis__ConnectionString` মেলান।
- **সব data মুছে নতুন করে শুরু:** `docker compose down -v`, তারপর `docker compose up -d`।
