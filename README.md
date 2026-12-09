# Student Fee ও Due Ledger

একটা প্রশিক্ষণ প্রতিষ্ঠানের Student-এর fee, payment, reverse ও দৈনিক collection-এর হিসাব।

**Stack:** .NET 8 (Minimal API, Dapper, Npgsql, DbUp) · PostgreSQL 16 · Redis · React 18 (Vite)

> কাজ চলছে। এখন শুধু scaffold (F0) শেষ; পুরো README শেষ ধাপে লেখা হবে।

## চালানোর ধাপ (এখন পর্যন্ত)

দরকার: Docker, .NET 8+ SDK, Node 18+।

```bash
# ১. Postgres ও Redis চালু
docker compose up -d

# ২. Backend (http://localhost:8080) — Swagger: /swagger
cd backend/src/FeeLedger.Api
dotnet run

# ৩. Frontend (http://localhost:5173), আরেকটা terminal-এ
cd frontend
npm install
npm run dev
```

Backend প্রথমবার চালু হলে নিজেই database migration চালায়।

## Environment variable

`.env.example` দেখুন।

| নাম | কাজ | ডিফল্ট |
|---|---|---|
| `ConnectionStrings__Postgres` | PostgreSQL connection | `localhost:5433`, db `feeledger` |
| `Redis__ConnectionString` | Redis connection | `localhost:6379` |
| `Cors__Origins` | frontend-এর origin (কমা দিয়ে আলাদা) | `http://localhost:5173` |
| `VITE_API_URL` | frontend থেকে backend-এর URL | `http://localhost:8080` |