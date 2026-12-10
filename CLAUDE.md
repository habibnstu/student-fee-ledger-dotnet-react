# Student Fee ও Due Ledger — Claude Code কাজের নিয়ম

## ভাষা ও স্টাইল
- Frontend: **plain JSX**।
- UI-র সব বার্তা ও error ইংরেজিতে।

## কাজের পদ্ধতি (সবচেয়ে গুরুত্বপূর্ণ)
1. আমার prompt ও নির্দেশ অনুযায়ী code লিখবে। নিজে থেকে কিছু যোগ করবে না।

## Stack
- Backend: C# .NET 8 Web API (Controller), তিন স্তর: `Controllers` (শুধু request নেয়) → `BusinessLayer` (সব লজিক) → `Models`। **Dapper + Npgsql**, **DbUp** (SQL ফাইল `backend/src/FeeLedger.Api/db/`, dll-এ embed, startup-এ নিজে চলে, advisory lock সহ)।
- DB: PostgreSQL 16। Cache: Redis (শুধু branch/program তালিকা, Redis ডাউন হলেও app চলবে)।
- Frontend: React 18 + Vite + react-router-dom, plain JSX।
- Backend `http://localhost:8080`। Postgres/Redis connection ও frontend-এর API URL **environment variable** দিয়ে বদলানো যাবে (`ConnectionStrings__Postgres`, `Redis__ConnectionString`, `VITE_API_URL`)।
- Folder: `backend/`, `frontend/`, root-এ `docker-compose.yml`, `README.md`, `DECISIONS.md`, `AI_USAGE.md`।

## ব্যবসার নিয়ম (বাধ্যতামূলক)
**হিসাব**
- সব টাকা পূর্ণ সংখ্যা (`int`)। discountPercent ০–১০০, দশমিকের পর সর্বোচ্চ ২ ঘর; DB-তে basis point (`DiscountBp` = % × ১০০)।
- discount = `(totalFee × bp + 5000) / 10000` (integer division, ঠিক .৫ হলে উপরে, ৮৭.৫ → ৮৮)। payable = totalFee − discount।
- ভর্তির সময় প্রতিটা course-এর fee `tblStudentCourse.FeeAtAdmission`-এ কপি; student-এ total/discount/payable সেভ। পরে course fee বদলালে পুরনো student অপরিবর্তিত।
- due = totalPayable − (reverse **না** হওয়া সব payment-এর যোগফল)। due কখনো আলাদা column-এ জমা রাখা হবে না।
- due-এর বেশি টাকা নেওয়া যাবে না → **422** (একসাথে অনেক cashier হলেও)।

**Receipt ও reverse**
- Receipt নম্বর ১০ digit = branchNo (৩ digit) + ক্রমিক (৭ digit)। প্রতি branch-এ ধারাবাহিক, **gap বা duplicate নেই**, ব্যর্থ payment হলেও না।
- তাই `tblBranchReceiptCounter` row `UPDATE ... SET LastSeq = LastSeq + 1 ... RETURNING` payment-এর **একই transaction-এ**। PostgreSQL SEQUENCE receipt-এ ব্যবহার করবে না (rollback-এ gap হয়)।
- Payment মোছা/বদলানো যাবে না (DB trigger সহ)। ভুল হলে reverse: কারণ বাধ্যতামূলক, একটা payment একবারই (`UNIQUE(PaymentId)`, দ্বিতীয়বার **409**)। Reversal-এর আলাদা receipt নম্বর নেই।
- Payment/reversal-এ lock-এর ক্রম সব জায়গায় এক: **আগে student row (`FOR UPDATE`), তারপর branch counter**।
- Double-click/retry-এ একটার বেশি payment নয়: UI-তে `useSubmit` (ref lock) + `Idempotency-Key` header + DB `UNIQUE`।

**Report ও সময়**
- Payment গোনা হয় `ReceivedAt`-এর দিনে; reversal গোনা হয় `ReversedAt`-এর দিনে, মূল payment-এর branch-এ। পরে reverse হলেও আগের দিনের report বদলাবে না।
- "দিন" = বাংলাদেশের দিন (UTC+6, `[00:00, পরের দিন 00:00)`), server যে timezone-এই চলুক। `receivedAt` ভবিষ্যতের হতে পারবে না (400)।
- UI-তে সব তারিখ-সময় `Asia/Dhaka`-তে (`Intl`), browser timezone যা-ই হোক।

**Error ও UI**
- সব error `{ "code": "...", "message": "human-readable English message" }`। status: 400 ভুল input, 404 নেই, 409 দ্বিতীয়বার reverse/নাম আছে, 422 due-এর বেশি।
- UI-তে কোথাও blank page বা শুধু console error চলবে না: server বন্ধ, ভুল input, due-এর বেশি সব ক্ষেত্রে স্ক্রিনে ইংরেজি বার্তা। Error boundary রাখবে।
- Login নেই। উপরে branch dropdown, payment সেই branch-এর নামে। সব কাজ UI থেকে (Postman/DB লাগবে না)।

## API (১১টা)
`POST/GET /branches`, `POST/GET /programs`, `PATCH /courses/{courseId}`, `POST /students`, `GET /students`, `GET /students/{studentId}`, `POST /students/{studentId}/payments` (header `Idempotency-Key`, body-তে `amount`, ঐচ্ছিক `receivedAt`, `branchId`), `POST /payments/{paymentId}/reversal`, `GET /branches/{branchId}/collections?date=YYYY-MM-DD`। বোনাস: `GET /branches/{branchId}/dues`।

## Feature তালিকা (এই ক্রমে, প্রতিটার শেষে থামবে)
- **F0 Scaffold:** repo, backend project, DbUp (এখনো কোনো table নেই), error middleware, `/health`, Swagger, CORS, docker-compose (postgres + redis), frontend Vite + router + layout + `api.js` + toast + error boundary। `.gitignore`, `.env.example`।
- **F1 Branch:** `tblBranch`, `tblBranchReceiptCounter` + `POST/GET /branches` + উপরের branch dropdown ও branch তৈরির form।
- **F2 Program ও Course:** `tblProgram`, `tblCourse` + `POST/GET /programs`, `PATCH /courses/{id}` + Setup পেজ (program তৈরি, fee বদল) + Redis cache (branch/program)।
- **F3 ভর্তি:** `tblStudent`, `tblStudentCourse` + `POST /students` (হিসাব ও snapshot) + ভর্তির পেজ (live preview, ভর্তির পর হিসাব দেখানো)।
- **F4 তালিকা ও details:** `GET /students` (নাম/মোবাইল search, due সহ), `GET /students/{id}` + তালিকা ও details পেজ (payment তালিকা এখনো খালি)।
- **F5 টাকা নেওয়া:** `tblPayment` + counter/lock/idempotency/422/receipt + "Take payment" form, double-click guard।
- **F6 Reverse:** `tblPaymentReversal` + append-only trigger + reverse API (409) + UI (কারণ সহ, confirm)।
- **F7 দৈনিক collection:** report index + `GET /branches/{id}/collections` + report পেজ।
- **F8 শক্ত করা:** concurrency test (২০০ parallel payment), integration test (rounding, 409, 422, timezone সীমানা), error-case UI পরীক্ষা, Redis ডাউন পরীক্ষা।
- **F9 বোনাস ও ডক:** due report, k6 load test, README, DECISIONS.md, AI_USAGE.md (শুধু সত্যিকারের ঘটনা, আমার কাছ থেকে জেনে), শেষ পরীক্ষা (নতুন clone → README ধাপে চালানো)।
