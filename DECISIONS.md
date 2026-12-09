# DECISIONS

প্রতিটা feature-এ যা ধরে নিয়েছি ও কেন।

## F0 Scaffold
- **Postgres-এর host port 5433।** `docker-compose.yml`-এ `5433:5432`, কারণ অনেকের মেশিনে আগে থেকেই Postgres 5432-এ চলে। Container-এর ভেতরে 5432-ই; env variable `ConnectionStrings__Postgres` দিয়ে যেকোনো port দেওয়া যায়।
- **DbUp 5.0.8।** নতুন `dbup-postgresql` 7.x নিজেই Npgsql 10 চায়, যা .NET 8-এর সাথে মেলে না। তাই Npgsql 8.0.5-এর সাথে চলা 5.0.8 নিয়েছি।
- **Migration-এ advisory lock।** একাধিক instance একসাথে উঠলে একটাই migrate করে (`pg_advisory_lock`), বাকিরা অপেক্ষা করে। Database তখনো না উঠলে startup-এ ৩০ বার (২ সেকেন্ড অন্তর) চেষ্টা করে।
- **সব error `{code, message}`।** অচেনা path (404), ভুল method (405), ভুল JSON (400) ও অপ্রত্যাশিত error (500)-ও বাংলা বার্তায়, যাতে UI-তে কখনো খালি বা ইংরেজি error না আসে।
- **Frontend-এ কোথাও না ধরা error toast-এ আসে।** Error boundary render-এর error ধরে, আর `unhandledrejection` ও `error` event toast দেখায়, যাতে শুধু console-এ error না থাকে।