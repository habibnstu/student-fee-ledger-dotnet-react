import { useRef, useState } from 'react';
import { api } from '../api.js';
import { useBranch } from './BranchContext.jsx';
import Icon from './Icon.jsx';
import { useToast } from './Toast.jsx';
import { formatDateTime, formatTaka, parseWholeNumber } from '../lib/format.js';
import { newIdempotencyKey } from '../lib/idempotency.js';
import { useSubmit } from '../lib/useSubmit.js';
import PaymentRow from './PaymentRow.jsx';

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

    if (!branch) return setError('Select your branch from the dropdown at the top first.');
    const amount = parseWholeNumber(amountText);
    if (amount === null || amount <= 0) return setError('The amount must be a whole number greater than 0 (e.g. 5000).');
    if (amount > due) return setError(`You cannot take more than the due. The current due is ${formatTaka(due)}.`);

    const body = { amount, branchId: branch.branchId };
    if (receivedAt) {
      const iso = toDhakaIso(receivedAt);
      if (Date.parse(iso) > Date.now()) return setError('The payment time cannot be in the future.');
      body.receivedAt = iso;
    }

    try {
      const result = await api.post(`/students/${student.studentId}/payments`, body, { 'Idempotency-Key': keyRef.current });
      toast.success(`${formatTaka(result.amount)} received. Receipt number ${result.receiptNo}.`);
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
      <h2>Take payment</h2>

      {due <= 0 ? (
        <p className="ok">The full amount has been paid; there is nothing more to collect.</p>
      ) : (
        <form onSubmit={submit} noValidate>
          <div className="form-row">
            <label>
              Amount (maximum {formatTaka(due)})
              <input
                value={amountText}
                onChange={(e) => changeAmount(e.target.value)}
                inputMode="numeric"
                placeholder="e.g. 5000"
                disabled={submitting}
              />
            </label>
            <label>
              Payment time (optional, Bangladesh time)
              <input
                type="datetime-local"
                value={receivedAt}
                max={dhakaNowInputValue()}
                onChange={(e) => changeReceivedAt(e.target.value)}
                disabled={submitting}
              />
            </label>
            <button type="button" className="secondary" disabled={submitting} onClick={() => changeAmount(String(due))}>
              Full due ({formatTaka(due)})
            </button>
            <button type="submit" disabled={submitting || !branch}>
              <Icon name="wallet" size={16} />
              {submitting ? 'Processing…' : 'Take payment'}
            </button>
          </div>
          <p className="muted">
            {branch ? `The payment will be recorded under branch ${String(branch.branchNo).padStart(3, '0')} — ${branch.name}.` : 'Select a branch from the dropdown at the top.'} If you leave the time blank, the current time is used.
          </p>
        </form>
      )}

      {/* form-এর বাইরে: due ০ হয়ে form সরে গেলেও (যেমন অন্য cashier সব নিয়ে ফেলেছে) বার্তাটা থাকে */}
      {error && (
        <p className="err" role="alert">
          {error}
        </p>
      )}

      <h2 className="section-gap">Payments</h2>
      {student.payments.length === 0 ? (
        <p className="muted">No payments yet.</p>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Receipt no.</th>
                <th className="num">Amount</th>
                <th>Received at</th>
                <th>Branch</th>
                <th>Status / action</th>
                <th className="action-col">Receipt</th>
              </tr>
            </thead>
            <tbody>
              {student.payments.map((p) => (
                <PaymentRow key={p.paymentId} payment={p} student={student} onChanged={onChanged} />
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
