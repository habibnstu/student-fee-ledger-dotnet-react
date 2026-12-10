import { useState } from 'react';
import { api } from '../api.js';
import { useToast } from './Toast.jsx';
import { formatDateTime, formatTaka } from '../lib/format.js';
import { useSubmit } from '../lib/useSubmit.js';

const MAX_REASON = 500;

// Payment তালিকার একটা সারি। reverse হওয়া হলে কেটে দেখায় (মুছে নয়), নইলে "Reverse" বাটন।
// প্রতি সারির নিজস্ব useSubmit, তাই একটা সারির double-click অন্যটাকে আটকায় না, আর নিজেরটা একবারের বেশি যায় না।
export default function PaymentRow({ payment: p, onChanged }) {
  const toast = useToast();
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState('');
  const [error, setError] = useState(null);

  const reversed = Boolean(p.reversedAt);

  const [confirm, submitting] = useSubmit(async (e) => {
    e?.preventDefault?.();
    setError(null);
    const text = reason.trim();
    if (!text) return setError('Reverse করার কারণ লিখুন।');
    if (text.length > MAX_REASON) return setError(`কারণ ${MAX_REASON} অক্ষরের বেশি হতে পারবে না।`);

    try {
      const r = await api.post(`/payments/${p.paymentId}/reversal`, { reason: text });
      toast.success(`রসিদ ${r.receiptNo}-এর ${formatTaka(r.amount)} reverse করা হয়েছে। এখন due ${formatTaka(r.due)}।`);
      setOpen(false);
      setReason('');
      await onChanged();
    } catch (err) {
      setError(err.message);
      // অন্য কেউ আগেই reverse করে ফেলে থাকলে (409) বা payment নেই (404): পাতার আসল অবস্থা দেখাই
      if (err.status === 409 || err.status === 404) {
        setOpen(false);
        await onChanged();
      }
    }
  });

  return (
    <>
      <tr className={reversed ? 'reversed' : undefined}>
        <td>{p.receiptNo}</td>
        <td className="num">{formatTaka(p.amount)}</td>
        <td>{formatDateTime(p.receivedAt)}</td>
        <td>{p.branchName}</td>
        <td>
          {reversed ? (
            <>
              <span className="badge badge-reversed">Reverse হয়েছে</span>
              <div className="muted">
                {formatDateTime(p.reversedAt)} — কারণ: {p.reversalReason}
              </div>
            </>
          ) : (
            <button type="button" className="secondary" disabled={open} onClick={() => setOpen(true)}>
              Reverse
            </button>
          )}
        </td>
      </tr>
      {open && !reversed && (
        <tr className="reverse-form-row">
          <td colSpan={5}>
            <form onSubmit={confirm} noValidate className="reverse-form">
              <p className="warn">
                রসিদ <strong>{p.receiptNo}</strong>-এর {formatTaka(p.amount)} reverse করবেন? এটা আর ফেরানো যাবে না। রসিদ নম্বরটা আর ব্যবহার হবে না, আর এই টাকা student-এর due-তে ফিরে যাবে।
              </p>
              <label className="field">
                Reverse করার কারণ (বাধ্যতামূলক)
                <textarea
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  rows={2}
                  maxLength={MAX_REASON}
                  placeholder="যেমন: ভুল student-এর নামে টাকা নেওয়া হয়েছিল"
                  disabled={submitting}
                  autoFocus
                />
              </label>
              {error && (
                <p className="err" role="alert">
                  {error}
                </p>
              )}
              <div className="form-actions">
                <button type="submit" className="danger" disabled={submitting}>
                  {submitting ? 'Reverse হচ্ছে…' : 'হ্যাঁ, reverse করুন'}
                </button>
                <button
                  type="button"
                  className="secondary"
                  disabled={submitting}
                  onClick={() => {
                    setOpen(false);
                    setError(null);
                  }}
                >
                  বাতিল
                </button>
              </div>
            </form>
          </td>
        </tr>
      )}
    </>
  );
}
