import { toAsciiDigits } from './format.js';

// টাকার হিসাব, সব পূর্ণ সংখ্যায়। Backend-এর Money.cs-এর সাথে হুবহু এক নিয়ম;
// এটা শুধু ভর্তির আগে preview দেখানোর জন্য। চূড়ান্ত হিসাব সবসময় server-এর।

// discount = (totalFee × bp + 5000) / 10000, পূর্ণসংখ্যার ভাগ। ঠিক .৫ হলে উপরে (৮৭.৫ → ৮৮)।
export function discountOf(totalFee, bp) {
  return Math.floor((totalFee * bp + 5000) / 10000);
}

// মোট discount-কে course-গুলোতে এমনভাবে ভাগ করে যেন যোগফল ঠিক মোট discount-এর সমান হয়।
export function allocateDiscount(fees, bp) {
  const total = discountOf(
    fees.reduce((a, b) => a + b, 0),
    bp
  );
  const shares = fees.map((f) => Math.floor((f * bp) / 10000));
  const rems = fees.map((f) => (f * bp) % 10000);
  let leftover = total - shares.reduce((a, b) => a + b, 0);

  const order = fees
    .map((_, i) => i)
    .filter((i) => rems[i] > 0)
    .sort((a, b) => rems[b] - rems[a] || a - b);
  for (const i of order) {
    if (leftover <= 0) break;
    shares[i] += 1;
    leftover -= 1;
  }
  return shares;
}

// "12.5" → 1250। ফাঁকা হলে ০। ০–১০০, দশমিকের পর সর্বোচ্চ ২ ঘর; নইলে null।
// float দিয়ে গুণ করি না, কারণ 0.07 × 100 = 7.000000000000001 হয়।
export function parsePercentToBp(text) {
  const t = toAsciiDigits(String(text ?? '').trim());
  if (t === '') return 0;
  const m = /^(\d{1,3})(?:\.(\d{1,2}))?$/.exec(t);
  if (!m) return null;
  const bp = Number(m[1]) * 100 + Number((m[2] ?? '').padEnd(2, '0') || 0);
  return bp > 10000 ? null : bp;
}

// 1250 → "12.5"
export function bpToPercentText(bp) {
  return String(bp / 100);
}
