# Student Fee ও Due Ledger

একটা প্রশিক্ষণ প্রতিষ্ঠানের student-এর fee, payment, reverse, দৈনিক collection ও due-র হিসাব। Login নেই; উপরের dropdown থেকে নিজের branch বেছে নিলে টাকা সেই branch-এর নামে নেওয়া হয়।

**Stack:** .NET 8 (Minimal API, Dapper, Npgsql, DbUp) · PostgreSQL 16 · Redis 7 · React 18 (Vite, plain JSX)

## যা দরকার

| টুল | কেন |
|---|---|
| Docker (Desktop বা Engine) + `docker compose` | Postgres ও Redis চালাতে |
| .NET SDK 8 বা তার নতুন (8.0 target করা) | backend ও test |
| Node.js 18+ (npm) | frontend |

## চালানোর ধাপ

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

প্রথমবার backend চালু হলে database migration নিজে চলে (DbUp, advisory lock সহ), হাতে কিছু করতে হয় না। browser-এ <http://localhost:5173> খুলুন।

> Postgres-এর host port **5433** (5432 নয়), যাতে মেশিনে আগে থেকে থাকা Postgres-এর সাথে সংঘাত না হয়।

### প্রথমবার ব্যবহারের ক্রম
1. **Setup:** একটা branch তৈরি করুন (যেমন "ঢাকা"), তারপর একটা program ও তার course-সহ fee।
2. **ভর্তি:** student-এর নাম, মোবাইল, program, course ও discount দিন। টিক দেওয়ার সাথে সাথে হিসাব দেখা যায়।
3. **Student তালিকা → নাম চাপুন:** details পাতায় "টাকা নাও" form, payment তালিকা ও "Reverse" বাটন।
4. **Collection:** তারিখ বেছে সেই দিনের payment ও reverse (বাংলাদেশের দিন)।
5. **Due report:** branch-এর বাকি টাকা, program অনুযায়ী।

## Test চালানো

### Backend integration test (৫৩টা)
Postgres চালু থাকতে হবে (`docker compose up -d`)। Test আলাদা `feeledger_test` database বানায় ও প্রতিবার নতুন করে তৈরি করে, আপনার সাধারণ data ছোঁয় না।

```bash
cd backend
dotnet test tests/FeeLedger.Tests
```

যা পরীক্ষা হয়: discount rounding (৮৭.৫ → ৮৮ সহ), fee snapshot, due-র বেশি 422, দ্বিতীয় reverse 409, receipt নম্বরে gap/duplicate নেই, বাংলাদেশ দিনের সীমানা (`23:59:59+06:00` / `00:00:00+06:00`), **২০০ parallel payment**, একই Idempotency-Key-তে ২০০ অনুরোধে ১টা payment, payment ও reverse মিশিয়ে চালালে deadlock নেই, Redis ডাউন, DB trigger (payment মোছা/বদলানো যায় না)।

Postgres-এর admin connection অন্য হলে: `TEST_POSTGRES_ADMIN="Host=...;Port=...;Database=postgres;Username=...;Password=..."`।

### UI error-case test (৪২টা check)
Backend ও frontend চালু রেখে (Chrome লাগে):

```bash
cd frontend
npm install
npm run e2e
```

server বন্ধ, ভুল input, due-এর বেশি, অচেনা পাতা, ভাঙা server-উত্তর: সব ক্ষেত্রে স্ক্রিনে বাংলা বার্তা আছে কিনা (blank page নয়) দেখে। Chrome অন্য জায়গায় থাকলে `CHROME_PATH` দিন। এটা চালু database-এ `E2E-` নামে নিজের data বানায়।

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

### আমার মেশিনে ফলাফল
**মেশিন:** Intel i7-6600U, ২ core / ৪ thread, laptop। **k6, backend (Release) ও Postgres/Redis (Docker) সব একই মেশিনে**, তাই সংখ্যাগুলো সাধারণ server-এর চেয়ে বেশ ধীর; এগুলো আপেক্ষিক তুলনার জন্য, পরম ক্ষমতার দাবি নয়।

| | শুধু payment (`MIX=writes`) | মিশ্র |
|---|---|---|
| তৈরি হওয়া payment | ৮,২৮৬ (**১০৭/সেকেন্ড**) | ৬,১১৫ (৭৯/সেকেন্ড) |
| ব্যর্থ বা অপ্রত্যাশিত status | **০** | **০** |
| payment latency (গড় / p95 / সর্বোচ্চ) | ৩১২ms / ৮৬৫ms / ২.৫s | ৩৬০ms / ১.০৮s / ৩.৮s |
| collection report p95 | — | ৪২১ms |
| due report p95 | — | ৩৩২ms |
| student তালিকা / details p95 | — | ২৪৩ms / ২৪৬ms |
| একই key-তে retry (নতুন payment হয়নি) | ৬৭৯ | ৪৫৩ |

**run-এর পর `verify.sql`:** দুই ক্ষেত্রেই প্রতি branch-এ receipt ১..N gap ও duplicate ছাড়া এবং counter-এর সাথে মেলে; কোনো student due-র বেশি দেয়নি; payment সংখ্যা = আলাদা Idempotency-Key সংখ্যা (retry-তে কিছু দুইবার বসেনি)।

**কেন এই গতি:** প্রতি branch-এর receipt নম্বর gap ছাড়া রাখতে প্রতিটা payment ওই branch-এর counter row-এ `UPDATE` করে এবং transaction শেষ হওয়া পর্যন্ত row আটকে রাখে। তাই এক branch-এর payment সারিতে চলে; এটা ইচ্ছাকৃত trade-off (দেখুন `DECISIONS.md`)। এই test-এ ২টা branch, তাই ২টা সারি। বেশি branch থাকলে সমান্তরালতা বাড়ে। ২০০ parallel-এর test-এর সময় connection pool ৩০-এ বেঁধে রাখি (`DECISIONS.md` F5), তাই ভিড়ে অনুরোধ pool-এ লাইনে দাঁড়ায়, Postgres-এর `too many clients` ঘটে না।

> Load test চালালে database-এ `LT-` নামে data জমে। পরিষ্কার করতে: `docker compose down -v` (সব data মুছে যায়)।

## Environment variable

`.env.example` দেখুন। ডিফল্ট মান docker-compose-এর সাথে মিলে, তাই সাধারণ চালানোয় কিছু দিতে হয় না।

| নাম | কাজ | ডিফল্ট |
|---|---|---|
| `ConnectionStrings__Postgres` | PostgreSQL connection | `Host=localhost;Port=5433;Database=feeledger;Username=postgres;Password=postgres` |
| `Redis__ConnectionString` | Redis connection (খালি বা ডাউন হলেও app চলে) | `localhost:6379,abortConnect=false` |
| `Cors__Origins` | frontend-এর origin (কমা দিয়ে আলাদা) | `http://localhost:5173` |
| `ASPNETCORE_URLS` | backend-এর address | `http://localhost:8080` |
| `VITE_API_URL` | frontend থেকে backend-এর URL | `http://localhost:8080` |
| `TEST_POSTGRES_ADMIN` | integration test-এর admin connection | docker-compose-এর ডিফল্ট |
| `CHROME_PATH`, `APP_URL`, `API_URL` | UI test | ডিফল্ট Chrome ও localhost |

Connection string-এ `Maximum Pool Size=…` না দিলে প্রতি instance-এ ৩০। একাধিক instance চালালে (instance সংখ্যা × pool) Postgres-এর `max_connections`-এর (ডিফল্ট ১০০) নিচে রাখুন। Migration একসাথে অনেক instance উঠলেও একটাই চালায় (advisory lock)।

## API

সব error `{ "code": "...", "message": "বাংলা বার্তা" }`। Status: 400 ভুল input, 404 নেই, 409 দ্বিতীয়বার reverse / নাম আছে / একই key ভিন্ন তথ্য, 422 due-এর বেশি, 503 ব্যস্ত বা database নেই।

| Method ও path | কাজ |
|---|---|
| `POST /branches`, `GET /branches` | branch তৈরি (receipt counter সহ), তালিকা |
| `POST /programs`, `GET /programs` | program ও course তৈরি, তালিকা |
| `PATCH /courses/{courseId}` | course-এর fee বদল (পুরনো student অপরিবর্তিত) |
| `POST /students` | ভর্তি: `name, mobile, branchId, programId, courseIds[], discountPercent` |
| `GET /students?q=&limit=&offset=` | নাম/মোবাইল খোঁজা, due সহ |
| `GET /students/{studentId}` | details: course-wise হিসাব, payment তালিকা (reverse সহ) |
| `POST /students/{studentId}/payments` | টাকা নেওয়া। header **`Idempotency-Key` বাধ্যতামূলক**; body `amount`, ঐচ্ছিক `receivedAt` (ISO 8601, ভবিষ্যতের নয়), `branchId` |
| `POST /payments/{paymentId}/reversal` | body `reason` (বাধ্যতামূলক); একবারই |
| `GET /branches/{branchId}/collections?date=YYYY-MM-DD` | বাংলাদেশের দিনের payment ও reverse, নিট |
| `GET /branches/{branchId}/dues` | (বোনাস) program অনুযায়ী due report |
| `GET /health` | server ও database-এর অবস্থা |

## Folder

```
backend/src/FeeLedger.Api/   API (Features/…, Infrastructure/…, db/ migration .sql ফাইল dll-এ embed)
backend/tests/FeeLedger.Tests/   integration test
frontend/                    React app (src/…), e2e/ UI test
loadtest/                    k6 script ও verify.sql
docker-compose.yml           Postgres 16 + Redis 7
DECISIONS.md                 কী ধরে নিয়েছি, trade-off, production-এ কী বদলাতাম
AI_USAGE.md                  AI tool-এর ব্যবহার
```

Migration ফাইল `001`–`006` (branch, program/course, student, payment, reversal + trigger, report index)। একবার commit হওয়া migration বদলানো হয়নি, নতুন ফাইল যোগ হয়েছে।
