// সব তারিখ-সময় Asia/Dhaka-তে দেখানো হয়, browser-এর timezone যা-ই হোক।
const TZ = 'Asia/Dhaka';

const dateTimeFmt = new Intl.DateTimeFormat('bn-BD', {
  timeZone: TZ,
  year: 'numeric',
  month: 'short',
  day: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: true,
});

const dateFmt = new Intl.DateTimeFormat('bn-BD', {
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

// টাকা সব পূর্ণ সংখ্যা
export function formatTaka(amount) {
  if (amount === null || amount === undefined) return '—';
  return `${new Intl.NumberFormat('bn-BD').format(amount)} ৳`;
}
