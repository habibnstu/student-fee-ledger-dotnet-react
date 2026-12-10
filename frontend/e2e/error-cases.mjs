// Error-case UI পরীক্ষা: server বন্ধ, ভুল input, due-এর বেশি, ভাঙা response — সব ক্ষেত্রে স্ক্রিনে English message,
// কখনো blank page বা শুধু console error নয়।
//
// চালানোর আগে: docker compose up -d, backend (localhost:8080), frontend (npm run dev, localhost:5173) চালু থাকতে হবে।
// Chrome/Edge লাগে (puppeteer-core নিজে browser আনে না): CHROME_PATH না দিলে Windows-এর ডিফল্ট Chrome ধরে।
//   cd frontend && npm install && npm run e2e
//
// প্রতিবার নিজের unique নামে data বানায়, তাই চালু database-এ চালালেও অন্য data নষ্ট হয় না।
import puppeteer from 'puppeteer-core';
import { randomUUID } from 'node:crypto';

const APP = process.env.APP_URL ?? 'http://localhost:5173';
const API = process.env.API_URL ?? 'http://localhost:8080';
const CHROME = process.env.CHROME_PATH ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const BN = /[A-Za-z]{4,}/; // readable English text

let failures = 0;
const check = (label, ok, extra = '') => {
  if (!ok) failures++;
  console.log(`${ok ? 'OK  ' : 'FAIL'} ${label}${ok ? '' : '  → ' + String(extra).slice(0, 300)}`);
};

const uid = () => randomUUID().slice(0, 8);
async function jpost(path, body, headers = {}) {
  const r = await fetch(API + path, { method: 'POST', headers: { 'Content-Type': 'application/json', ...headers }, body: JSON.stringify(body) });
  return { status: r.status, body: await r.json().catch(() => null) };
}
const jget = async (path) => (await fetch(API + path)).json();

// ---------- নিজের data ----------
const branch = (await jpost('/branches', { name: `E2E-${uid()}` })).body;
const other = (await jpost('/branches', { name: `E2E-${uid()}` })).body;
const prog = (await jpost('/programs', { name: `E2E-P-${uid()}`, courses: [{ name: 'Frontend', fee: 10000 }, { name: 'Backend', fee: 20000 }] })).body;
const admit = async (name) =>
  (await jpost('/students', { name, mobile: '01712345678', branchId: branch.branchId, programId: prog.programId, courseIds: [prog.courses[0].courseId], discountPercent: 0 })).body;
const payApi = (sid, amount) => jpost(`/students/${sid}/payments`, { amount, branchId: branch.branchId }, { 'Idempotency-Key': randomUUID() });
const student = await admit(`E2E Student ${uid()}`);

// ---------- browser ----------
const browser = await puppeteer.launch({ executablePath: CHROME, headless: 'new', args: ['--no-sandbox'] });
const pageErrors = [];

async function newPage(setup) {
  const page = await browser.newPage();
  await page.setViewport({ width: 1200, height: 1000 });
  await page.emulateTimezone('America/Los_Angeles'); // browser-এর timezone ইচ্ছে করে ভিন্ন
  page.on('pageerror', (e) => pageErrors.push(`${page.url()} → ${e.message}`));
  await page.evaluateOnNewDocument((id) => localStorage.setItem('feeledger.branchId', id), branch.branchId);
  if (setup) {
    await page.setRequestInterception(true);
    page.on('request', (req) => (req.url().startsWith(API) ? setup(req) : req.continue()));
  }
  return page;
}
const text = (page) => page.evaluate(() => document.body.innerText);
// মেনু/উপরের বার বাদে মূল অংশের লেখা (মেনুতে নিজেই ইংরেজি আছে, তাই পুরো পাতায় খুঁজলে error না দেখালেও পাস হয়ে যায়)
const mainText = (page) => page.evaluate(() => (document.querySelector('.content') ?? document.body).innerText);
const ERROR_WORDS = /went wrong|Could not|Cannot reach|try again|not found|unexpected|could not be|server/i;
const waitText = (page, t, timeout = 8000) => page.waitForFunction((s) => document.body.innerText.includes(s), { timeout }, t);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const clickText = (page, label) =>
  page.evaluate((l) => {
    const b = [...document.querySelectorAll('button')].find((x) => x.textContent.trim() === l);
    if (!b) throw new Error('বাটন নেই: ' + l);
    b.click();
  }, label);
async function setInput(page, selector, value, nth = 0) {
  await page.evaluate((sel, v, n) => {
    const el = document.querySelectorAll(sel)[n];
    const proto = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
    Object.getOwnPropertyDescriptor(proto, 'value').set.call(el, v);
    el.dispatchEvent(new Event('input', { bubbles: true }));
  }, selector, value, nth);
}
const errorText = (page) => page.evaluate(() => [...document.querySelectorAll('.err,[role=alert]')].map((e) => e.innerText).join(' | '));

// ================= ১. server বন্ধ: প্রতিটা পাতায় English message =================
console.log('\n== server বন্ধ ==');
const routes = ['/', '/setup', '/admission', '/students', `/students/${student.studentId}`, '/report', '/dues'];
for (const route of routes) {
  const page = await newPage((req) => req.abort('connectionrefused'));
  await page.goto(APP + route);
  await sleep(1800);
  const t = await mainText(page);
  check(`${route} — মূল অংশে English error and retry (blank নয়)`, ERROR_WORDS.test(t), t);
  await page.close();
}

// ================= ২. ভুল input =================
console.log('\n== ভুল input ==');
{
  const page = await newPage();
  await page.goto(APP + '/setup');
  await page.waitForSelector('form input');
  await clickText(page, 'Create branch');
  await waitText(page, 'Enter the branch name.');
  check('Setup: খালি branch নাম → English message', true);
  await setInput(page, 'form input', 'X');
  await setInput(page, 'form input', '1000', 1);
  await clickText(page, 'Create branch');
  await waitText(page, 'The branch number must be a whole number between 1 and 999');
  check('Setup: নম্বর ১০০০ → English message', true);
  await page.close();
}
{
  const page = await newPage();
  await page.goto(APP + '/admission');
  await page.waitForSelector('select');
  const before = (await jget('/students?limit=1')).total;

  await clickText(page, 'Admit student');
  await waitText(page, 'Enter the student name.');
  check('ভর্তি: নাম খালি → বার্তা', true);

  await setInput(page, 'form input', 'Test Name');
  await setInput(page, 'input[placeholder="01712345678"]', '123');
  await clickText(page, 'Admit student');
  await waitText(page, 'The mobile number is not valid');
  check('ভর্তি: মোবাইল 123 → বার্তা', true);

  await setInput(page, 'input[placeholder="01712345678"]', '01712345678');
  await page.select('form select', prog.programId);
  await clickText(page, 'Admit student');
  await waitText(page, 'Select at least one course.');
  check('ভর্তি: course না বেছে → বার্তা', true);

  await page.click('.pick input'); // প্রথম course
  for (const bad of ['101', '12.345', '-1', 'abc']) {
    await setInput(page, 'input[placeholder^="e.g. 15"]', bad);
    await clickText(page, 'Admit student');
    await sleep(300);
    const e = await errorText(page);
    check(`ভর্তি: discount "${bad}" → English message`, BN.test(e) && e.includes('Discount'), e);
  }
  const after = (await jget('/students?limit=1')).total;
  check('ভুল input-এ কোনো student তৈরি হয়নি', after === before, `${before} → ${after}`);
  await page.close();
}

// ================= ৩. payment: ভুল amount, due-এর বেশি, অন্য cashier আগে নিয়ে ফেলেছে =================
console.log('\n== payment ও reverse ==');
{
  const page = await newPage();
  await page.goto(APP + `/students/${student.studentId}`);
  await page.waitForSelector('input[inputmode=numeric]');
  for (const [bad, expect] of [['abc', 'greater than 0'], ['0', 'greater than 0'], ['-5', 'greater than 0'], ['10.5', 'greater than 0'], ['99999', 'more than the due']]) {
    await setInput(page, 'input[inputmode=numeric]', bad);
    await clickText(page, 'Take payment');
    await sleep(250);
    const e = await errorText(page);
    check(`payment "${bad}" → English message`, e.includes(expect), e);
  }
  check('ভুল amount-এ কোনো payment হয়নি', (await jget(`/students/${student.studentId}`)).totalPaid === 0);

  // অন্য cashier ইতিমধ্যে পুরো টাকা নিয়ে ফেলেছে; এই পাতা পুরনো (due ১০,০০০ দেখাচ্ছে)
  await payApi(student.studentId, 10000);
  await setInput(page, 'input[inputmode=numeric]', '5000');
  await clickText(page, 'Take payment');
  await waitText(page, 'due');
  await sleep(600);
  const t = await text(page);
  check('পুরনো পাতায় due-এর বেশি → 422-র English message থাকে (উধাও হয় না), পাতা নতুন অবস্থায়', BN.test(await errorText(page)) && t.includes('The full amount has been paid'), await errorText(page));
  check('server-এ ১০,০০০-এর বেশি জমা হয়নি', (await jget(`/students/${student.studentId}`)).totalPaid === 10000);

  // reverse: কারণ ছাড়া
  await clickText(page, 'Reverse');
  await page.waitForSelector('textarea');
  await clickText(page, 'Yes, reverse');
  await waitText(page, 'Enter a reason for the reversal.');
  check('Reverse: কারণ ছাড়া → বার্তা, কিছু reverse হয়নি', (await jget(`/students/${student.studentId}`)).totalPaid === 10000);
  await page.close();
}

// ================= ৪. অচেনা পথ ও student =================
console.log('\n== অচেনা পথ ==');
{
  const page = await newPage();
  await page.goto(APP + '/no/such/page');
  await sleep(800);
  let t = await mainText(page);
  check('অচেনা path → "not found" page', /not found/i.test(t), t);
  await page.goto(APP + `/students/${randomUUID()}`);
  await waitText(page, 'not found');
  check('অচেনা student → English message', true);
  await page.goto(APP + '/students/abc');
  await waitText(page, 'not found');
  check('ভুল ID (abc) → English message', true);
  await page.close();
}

// ================= ৫. server ভুল/ভাঙা উত্তর দিলে =================
console.log('\n== ভাঙা উত্তর ==');
const brokenCases = [
  ['500 + HTML (proxy/gateway)', (req) => req.respond({ status: 500, contentType: 'text/html', body: '<html><body>Internal Server Error</body></html>' })],
  ['200 কিন্তু ভাঙা JSON', (req) => req.respond({ status: 200, contentType: 'application/json', body: '{"items": [' })],
  ['200 কিন্তু অপ্রত্যাশিত গঠন ({})', (req) => req.respond({ status: 200, contentType: 'application/json', body: '{}' })],
  ['502 খালি body', (req) => req.respond({ status: 502, contentType: 'text/plain', body: '' })],
];
for (const [label, handler] of brokenCases) {
  for (const route of ['/students', `/students/${student.studentId}`, '/report']) {
    const page = await newPage((req) => (/\/(students|branches\/[^/]+\/collections)(\/|\?|$)/.test(new URL(req.url()).pathname + new URL(req.url()).search) ? handler(req) : req.continue()));
    await page.goto(APP + route);
    await sleep(1500);
    const t = await mainText(page);
    check(`${label} — ${route}: মূল অংশে English error message (not blank, not a raw technical error)`, ERROR_WORDS.test(t) && !/Internal Server Error|SyntaxError|undefined|Unexpected token/.test(t), t);
    await page.close();
  }
}

// ================= ৬. console error =================
check('কোথাও uncaught JS error নেই', pageErrors.length === 0, pageErrors.join(' || '));

await browser.close();
console.log(failures === 0 ? '\nসব ঠিক' : `\n${failures}টা FAIL`);
process.exit(failures === 0 ? 0 : 1);
