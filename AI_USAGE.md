# AI_USAGE

## কোন tool, কোথায়

আমি **Claude Code** (VS Code extension, model: Claude Sonnet 5.5) ব্যবহার করেছি, মূলত **কোড লেখার জন্য**। আমার দেওয়া নিয়ম ও নির্দেশ অনুযায়ী এটা দিয়ে লেখা হয়েছে:

- backend (C#), SQL migration
- frontend (React)
- integration test, UI test, k6 load test
- README ও DECISIONS.md-এর খসড়া

**ChatGPT** ব্যবহার করেছি Claude Code-কে দেওয়ার নিয়ম-ফাইল (`CLAUDE.md`) লিখতে। stack, নাম রাখার নিয়ম, ব্যবসার নিয়ম ও feature-এর ক্রম আমি ঠিক করে ChatGPT-র সাহায্যে গুছিয়ে লিখেছি। প্রকল্পের কোনো কোড ChatGPT দিয়ে লেখা হয়নি।

Copilot বা অন্য কোনো AI tool ব্যবহার করিনি।

## আমি নিজে যা করেছি

- **নিয়ম ও কাঠামো ঠিক করা:** stack, folder, table ও column-এর নাম রাখার নিয়ম, ব্যবসার নিয়ম (discount rounding, receipt নম্বর, lock-এর ক্রম, reverse, বাংলাদেশের দিন) এবং feature-এর ক্রম আমি ঠিক করেছি এবং ChatGPT-র সাহায্যে `CLAUDE.md`-তে গুছিয়ে লিখেছি। Claude Code সেই নিয়ম মেনে কাজ করেছে।
- **পরিবেশ তৈরি:** WSL2 ও Docker Desktop আমি নিজে install করেছি এবং চালু রেখেছি।
- **Backend-এর কাঠামো:** Controller, BusinessLayer, Models এই তিন স্তরে সাজাতে আমি নির্দেশ দিয়েছি। এই স্তর-কাঠামো আমি ঠিক করেছি, আর Minimal API থেকে Controller-এ বদলানোর সিদ্ধান্তও আমার।
- **কাজ ভাগ করা:** প্রথমে backend আর frontend-এর খালি project, তারপর backend-কে database-এর সাথে জোড়া, তারপর frontend-কে API-র সাথে। হোম পাতায় server-এর health check দিয়ে শুরু। এরপর একটা একটা করে feature।
- **প্রতিটা feature নিজে পরীক্ষা:** feature শেষ হলে আমি নিজে data দিয়ে চালিয়ে দেখেছি। ঠিক থাকলে তবেই "next" বলে পরের feature-এ গেছি।
- **Git ও জমা:** commit-এর নিয়ম আমি ঠিক করেছি, আর push সবসময় আমি নিজে করি। AI কখনো push করেনি।


## AI যেখানে ভুল করেছিল

প্রতিটা ভুলের পাশে লেখা আছে সেটা কীভাবে ধরা পড়ল। সবগুলোই build বা test ধরেছে।

**১. ফাইলে BOM ঢুকিয়েছিল।**
PowerShell-এর `Set-Content -Encoding utf8` ফাইলের শুরুতে BOM বসিয়ে `package.json` ভেঙে দেয়।
ধরা পড়ে: frontend build-এ parse error।
ঠিক করা: সব ফাইল থেকে BOM সরানো; ওই কমান্ড আর ব্যবহার করা হয়নি।

**২. Dapper-এ ভুল ধরন ও string-এর ভুল।**
Nullable value-tuple ব্যবহার করেছিল, যা Dapper map করতে পারে না। এক জায়গায় `$` ছাড়া string-এ `{...}` রেখে SQL ভেঙেছিল।
ধরা পড়ে: compile ও চালানোর সময় error।
ঠিক করা: আলাদা row class ও `$@"..."`।

**৩. Double-click-এ পাতা reload হতো।**
Form-এ দ্রুত দুইবার চাপলে `useSubmit` lock থাকা অবস্থায় browser-এর নিজের submit চলে পাতা reload করে ফেলত।
ধরা পড়ে: headless Chrome UI test।
ঠিক করা: `preventDefault` আগে, তারপর lock-এর পরীক্ষা।

**৪. Connection pool-এর সীমা ছিল না।**
২০০ parallel payment চালালে ১৩টা request 500 পায় (`53300 too many clients`)।
ধরা পড়ে: ২০০ parallel test।
ঠিক করা: pool সর্বোচ্চ ৩০, lock timeout, আর ব্যস্ত অবস্থায় 500-এর বদলে 503 ও বাংলা বার্তা।

**৫. 422-এ error বার্তা উধাও হতো।**
Due-র বেশি টাকা দিলে due ০ হয়ে form সরে যেত, সাথে error বার্তাও।
ধরা পড়ে: UI test।
ঠিক করা: বার্তা form-এর বাইরে রাখা।

**৬. অস্পষ্ট তারিখে ভুল দিনে payment।**
`receivedAt` হিসেবে `12/08/2026 10:00` নিঃশব্দে ৮ ডিসেম্বর ধরে payment বসিয়ে দিত (মাস/দিন অস্পষ্ট)।
ধরা পড়ে: integration test লেখার সময়।
ঠিক করা: শুধু ISO 8601 গ্রহণ।

**৭. দুর্বল UI test।**
প্রথম UI error-test পুরো পাতায় বাংলা খুঁজত। মেনুতেই বাংলা, তাই error না দেখালেও test পাস হয়ে যেত।
ধরা পড়ে: প্রথমবারেই ৪১টা check পাস হওয়ায় সন্দেহ হলো। তারপর শুধু মূল অংশে নির্দিষ্ট error-বার্তা খুঁজে আবার চালানো হয়।
ফল: এতে `/report`-এর আসল ত্রুটি ধরা পড়ে (server বন্ধ হলে আসল সমস্যার বদলে "branch বাছুন" দেখাত)। সেটা ঠিক করা হয়েছে।

**৮. k6 script-এ `Intl`।**
k6-তে `Intl` নেই, তাই collection অনুরোধ আসলে চলছিলই না। ফলে প্রথম load-test সংখ্যা বেশি ভালো দেখাত।
ধরা পড়ে: Debug থেকে Release-এ গিয়ে সংখ্যা কমে যাওয়ায় সন্দেহ হলো।
ঠিক করা: বাংলাদেশের তারিখ হাতে হিসাব (UTC+৬)।

