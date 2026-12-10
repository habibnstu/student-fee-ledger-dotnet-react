// k6 load test: টাকা নেওয়ার পথে চাপ, সাথে report ও তালিকা পড়ার মিশ্র কাজ।
// চালানো: README-র "Load test" অংশ দেখুন।
//
// প্রতিটা payment-এর unique Idempotency-Key; কিছু অনুরোধ ইচ্ছে করে একই key-তে আবার পাঠানো হয় (retry-র অনুকরণ),
// তারা 200 পায় ও নতুন payment হয় না। student-এর fee সর্বোচ্চ (১ কোটি), তাই 422 (due-র বেশি) আসার কথা নয়;
// এলে সেটা গোনা হয় ও থ্রেশহোল্ড ব্যর্থ হয়।
import http from 'k6/http';
import { check } from 'k6';
import { Counter, Trend } from 'k6/metrics';
import { uuidv4 } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

const BASE = __ENV.BASE_URL || 'http://localhost:8080';
const STUDENTS = Number(__ENV.STUDENTS || 100);
const JSON_H = { 'Content-Type': 'application/json' };

const created = new Counter('payments_created');      // 201
const replayed = new Counter('payments_replayed');    // 200 (একই key)
const unexpected = new Counter('unexpected_status');  // এ ছাড়া যা কিছু
const payLatency = new Trend('payment_latency', true);
// endpoint-ভিত্তিক সময়, কোনটা ধীর বোঝার জন্য
const lat = {
  list: new Trend('lat_students_list', true),
  details: new Trend('lat_student_details', true),
  collections: new Trend('lat_collections', true),
  dues: new Trend('lat_dues', true),
};
// MIX=writes দিলে শুধু payment (লেখার পথ আলাদা করে মাপতে)
const WRITES_ONLY = __ENV.MIX === 'writes';

export const options = {
  scenarios: {
    mixed: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '15s', target: 30 },
        { duration: '45s', target: 60 },
        { duration: '15s', target: 0 },
      ],
      gracefulRampDown: '10s',
    },
  },
  thresholds: {
    unexpected_status: ['count==0'],            // শুধু প্রত্যাশিত status
    // সীমা ২-core laptop-এর জন্য (k6, API, Postgres সব একই মেশিনে)। README-তে আসল ফলাফল ও কারণ আছে।
    payment_latency: ['p(95)<1500'],
    http_req_duration: ['p(95)<1500'],
    checks: ['rate>0.999'],
  },
};

function post(path, body, key) {
  const headers = key ? { ...JSON_H, 'Idempotency-Key': key } : JSON_H;
  return http.post(`${BASE}${path}`, JSON.stringify(body), { headers });
}

export function setup() {
  const tag = uuidv4().slice(0, 8);
  const mkBranch = (n) => JSON.parse(post('/branches', { name: `LT-${tag}-${n}` }).body);
  const branches = [mkBranch('A'), mkBranch('B')];
  const program = JSON.parse(post('/programs', { name: `LT-P-${tag}`, courses: [{ name: 'C', fee: 10000000 }] }).body);
  const students = [];
  for (let i = 0; i < STUDENTS; i++) {
    const r = post('/students', {
      name: `LT Student ${tag}-${i}`, mobile: '01712345678', branchId: branches[i % 2].branchId,
      programId: program.programId, courseIds: [program.courses[0].courseId], discountPercent: 0,
    });
    students.push(JSON.parse(r.body).studentId);
  }
  return { branches: branches.map((b) => b.branchId), students };
}

export default function (data) {
  const roll = Math.random();
  const student = data.students[Math.floor(Math.random() * data.students.length)];
  const branch = data.branches[Math.floor(Math.random() * data.branches.length)];

  if (WRITES_ONLY || roll < 0.65) {
    // টাকা নেওয়া; ৮% ক্ষেত্রে একই key-তে আবার পাঠাই
    const key = uuidv4();
    const body = { amount: 10, branchId: branch };
    const r = post(`/students/${student}/payments`, body, key);
    payLatency.add(r.timings.duration);
    const ok = check(r, { 'payment 201': (x) => x.status === 201 });
    if (ok) created.add(1); else unexpected.add(1);
    if (ok && Math.random() < 0.08) {
      const again = post(`/students/${student}/payments`, body, key);
      const ok2 = check(again, { 'replay 200': (x) => x.status === 200 });
      if (ok2) replayed.add(1); else unexpected.add(1);
    }
  } else if (roll < 0.80) {
    const r = http.get(`${BASE}/students?q=LT%20Student&limit=20`);
    lat.list.add(r.timings.duration);
    if (!check(r, { 'list 200': (x) => x.status === 200 })) unexpected.add(1);
  } else if (roll < 0.90) {
    const r = http.get(`${BASE}/students/${student}`);
    lat.details.add(r.timings.duration);
    if (!check(r, { 'details 200': (x) => x.status === 200 })) unexpected.add(1);
  } else if (roll < 0.96) {
    // k6-তে Intl নেই; বাংলাদেশের আজকের তারিখ = UTC + ৬ ঘণ্টা
    const today = new Date(Date.now() + 6 * 3600 * 1000).toISOString().slice(0, 10);
    const r = http.get(`${BASE}/branches/${branch}/collections?date=${today}`);
    lat.collections.add(r.timings.duration);
    if (!check(r, { 'collections 200': (x) => x.status === 200 })) unexpected.add(1);
  } else {
    const r = http.get(`${BASE}/branches/${branch}/dues`);
    lat.dues.add(r.timings.duration);
    if (!check(r, { 'dues 200': (x) => x.status === 200 })) unexpected.add(1);
  }
}
