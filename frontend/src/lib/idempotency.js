// প্রতিটা "Take payment" প্রচেষ্টার জন্য একটা অনন্য নম্বর (Idempotency-Key)।
// একই নম্বরে আবার পাঠালে server নতুন payment না করে আগেরটাই ফেরত দেয়।
export function newIdempotencyKey() {
  const c = globalThis.crypto;
  // randomUUID শুধু https বা localhost-এ থাকে; অন্য ঠিকানায় (যেমন LAN-এর IP) নেই, তাই বিকল্প রাখা হয়েছে
  if (c && typeof c.randomUUID === 'function') return c.randomUUID();
  const bytes = new Uint8Array(16);
  if (c && typeof c.getRandomValues === 'function') c.getRandomValues(bytes);
  else for (let i = 0; i < 16; i++) bytes[i] = Math.floor(Math.random() * 256);
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = [...bytes].map((b) => b.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
