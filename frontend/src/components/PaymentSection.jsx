import { useRef, useState } from 'react';
import { api } from '../api.js';
import { useBranch } from './BranchContext.jsx';
import { useToast } from './Toast.jsx';
import { formatDateTime, formatTaka, parseWholeNumber } from '../lib/format.js';
import { newIdempotencyKey } from '../lib/idempotency.js';
import { useSubmit } from '../lib/useSubmit.js';

// datetime-local-এর মান "2026-12-10T14:30" — এটা বাংলাদেশের ঘড়ির সময় ধরা হয় (browser-এর timezone যা-ই হোক)
// এবং +06:00 জুড়ে পাঠানো হয়, তাই cashier-এর computer-এর timezone-এ কিছু আসে-যায় না।
function dhakaNowInputValue() {
  const parts = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Dhaka',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(new Date());
  const get = (t) => parts.find((p) => p.type === t).value;
  return `${get('year')}-${get('month')}-${get('day')}T${get('hour')}:${get('minute')}`;
}

function toDhakaIso(inputValue) {
  const v = inputValue.length === 16 ? `${inputValue}:00` : inputValue;
  return `${v}+06:00`;
}

export default function PaymentSection({ student, onChanged }) {
  const { selected: branch } = useBranch();
  const toast = useToast();
  const [amountText, setAmountText] = useState('');
  const [receivedAt, setReceivedAt] = useState('');
  const [error, setError] = useState(null);
  // একই তথ্য আবার পাঠালে (double-click বা retry) একই key, তাই server একটার বেশি payment করে না।
  // তথ্য বদলালে বা সফল হলে নতুন key।
  const keyRef = useRef(newIdempotencyKey());

  const due = student.due;

  const changeAmount = (v) => {
    setAmountText(v);
    keyRef.current = newIdempotencyKey();
  };
  const changeReceivedAt = (v) => {
    setReceivedAt(v);
    keyRef.current = newIdempotencyKey();
  };

  const [submit, submitting] = useSubmit(async (e) => {
    e.preventDefault();
    setError(null);

    if (!branch) return setError('উপরের dropdown থেকে আগে নিজের branch বাছুন।');
    const amount = parseWholeNumber(amountText);
    if (amount === null || amount <= 0) return setError('টাকার অঙ্ক ০-র বেশি একটা পূর্ণ সংখ্যা হতে হবে (যেমন 5000)।');
    if (amount > due) return setError(`due-এর বেশি টাকা নেওয়া যাবে না। এখন due আছে ${formatTaka(due)}।`);

    const body = { amount, branchId: branch.branchId };
    if (receivedAt) {
      const iso = toDhakaIso(receivedAt);
      if (Date.parse(iso) > Date.now()) return setError('টাকা নেওয়ার সময় ভবিষ্যতের হতে পারবে না।');
      body.receivedAt = iso;
    }

    try {
      const result = await api.post(`/students/${student.studentId}/payments`, body, { 'Idempotency-Key': keyRef.current });
      toast.success(`${formatTaka(result.amount)} নেওয়া হয়েছে। রসিদ নম্বর ${result.receiptNo}।`);
      setAmountText('');
      setReceivedAt('');
      keyRef.current = newIdempotencyKey();
      await onChanged();
    } catch (err) {
      setError(err.message);
      // due হয়তো অন্য cashier বদলে দিয়েছে; নতুন অবস্থা দেখাই। নেটওয়ার্ক-সমস্যা হলে key একই রাখি, retry নিরাপদ।
      if (err.status === 422 || err.status === 409) {
        keyRef.current = newIdempotencyKey();
        await onChanged();
      }
    }
  });

  return (
    <div className="card">
      <h2>টাকা নাও</h2>

      {due <= 0 ? (
        <p className="ok">সব টাকা জমা হয়ে গেছে, আর নেওয়ার কিছু নেই।</p>
      ) : (
        <form onSubmit={submit} noValidate>
          <div className="form-row">
            <label>
              টাকার অঙ্ক (সর্বোচ্চ {formatTaka(due)})
              <input
                value={amountText}
                onChange={(e) => changeAmount(e.target.value)}
                inputMode="numeric"
                placeholder="যেমন: 5000"
                disabled={submitting}
              />
            </label>
            <label>
              টাকা নেওয়ার সময় (ঐচ্ছিক, বাংলাদেশ সময়)
              <input
                type="datetime-local"
                value={receivedAt}
                max={dhakaNowInputValue()}
                onChange={(e) => changeReceivedAt(e.target.value)}
                disabled={submitting}
              />
            </label>
            <button type="button" className="secondary" disabled={submitting} onClick={() => changeAmount(String(due))}>
              পুরো due ({formatTaka(due)})
            </button>
            <button type="submit" disabled={submitting || !branch}>
              {submitting ? 'নেওয়া হচ্ছে…' : 'টাকা নাও'}
            </button>
          </div>
          <p className="muted">
            {branch ? `Payment ${String(branch.branchNo).padStart(3, '0')} — ${branch.name} branch-এর নামে হবে।` : 'উপরের dropdown থেকে branch বাছুন।'} সময় ফাঁকা রাখলে এখনকার সময় ধরা হবে।
          </p>
        </form>
      )}

      {/* form-এর বাইরে: due ০ হয়ে form সরে গেলেও (যেমন অন্য cashier সব নিয়ে ফেলেছে) বার্তাটা থাকে */}
      {error && (
        <p className="err" role="alert">
          {error}
        </p>
      )}

      <h2 className="section-gap">Payment তালিকা</h2>
      {student.payments.length === 0 ? (
        <p className="muted">এখনো কোনো payment নেই।</p>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>রসিদ নম্বর</th>
                <th className="num">টাকা</th>
                <th>টাকা নেওয়ার সময়</th>
                <th>Branch</th>
              </tr>
            </thead>
            <tbody>
              {student.payments.map((p) => (
                <tr key={p.paymentId}>
                  <td>{p.receiptNo}</td>
                  <td className="num">{formatTaka(p.amount)}</td>
                  <td>{formatDateTime(p.receivedAt)}</td>
                  <td>{p.branchName}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
