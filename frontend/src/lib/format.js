// সব তারিখ-সময় Asia/Dhaka-তে দেখানো হয়, browser-এর timezone যা-ই হোক।
const TZ = 'Asia/Dhaka';

const dateTimeFmt = new Intl.DateTimeFormat('en-US', {
  timeZone: TZ,
  year: 'numeric',
  month: 'short',
  day: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: true,
});

const dateFmt = new Intl.DateTimeFormat('en-US', {
  timeZone: TZ,
  year: 'numeric',
  month: 'short',
  day: 'numeric',
});

export function formatDateTime(value) {
  if (!value) return '—';
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? '—' : dateTimeFmt.format(d);
}

export function formatDate(value) {
  if (!value) return '—';
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? '—' : dateFmt.format(d);
}

// বাংলা অঙ্ক (০–৯) লিখলেও যেন কাজ করে
export function toAsciiDigits(text) {
  return text.replace(/[০-৯]/g, (d) => String('০১২৩৪৫৬৭৮৯'.indexOf(d)));
}

// পূর্ণ সংখ্যা (০ বা বেশি) পার্স করে। ফাঁকা, দশমিক, ঋণাত্মক বা অক্ষর থাকলে null।
export function parseWholeNumber(text) {
  const t = toAsciiDigits(String(text ?? '').trim().replace(/,/g, ''));
  if (!/^\d+$/.test(t)) return null;
  const n = Number(t);
  return Number.isSafeInteger(n) ? n : null;
}

const numberFmt = new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 });

export function formatNumber(n) {
  return n === null || n === undefined ? '—' : numberFmt.format(n);
}

// টাকা সব পূর্ণ সংখ্যা
export function formatTaka(amount) {
  if (amount === null || amount === undefined) return '—';
  const text = new Intl.NumberFormat('en-US').format(Math.abs(amount));
  return amount < 0 ? `-৳${text}` : `৳${text}`;
}
