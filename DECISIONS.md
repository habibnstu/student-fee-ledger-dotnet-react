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
