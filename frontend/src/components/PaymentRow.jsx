import { useState } from 'react';
import { api } from '../api.js';
import Icon from './Icon.jsx';
import { useToast } from './Toast.jsx';
import { formatDateTime, formatTaka } from '../lib/format.js';
import { useSubmit } from '../lib/useSubmit.js';
import { downloadReceiptPdf } from '../lib/receiptPdf.js';

const MAX_REASON = 500;

// Paymentsর একটা সারি। reverse হওয়া হলে কেটে দেখায় (মুছে নয়), নইলে "Reverse" বাটন।
// প্রতি সারির নিজস্ব useSubmit, তাই একটা সারির double-click অন্যটাকে আটকায় না, আর নিজেরটা একবারের বেশি যায় না।
export default function PaymentRow({ payment: p, student, onChanged }) {
  const toast = useToast();
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState('');
  const [error, setError] = useState(null);

  const reversed = Boolean(p.reversedAt);

  function downloadReceipt() {
    try {
      downloadReceiptPdf({ payment: p, student });
    } catch {
      toast.error('Could not create the receipt PDF. Please try again.');
    }
  }

  const [confirm, submitting] = useSubmit(async (e) => {
    e?.preventDefault?.();
    setError(null);
    const text = reason.trim();
    if (!text) return setError('Enter a reason for the reversal.');
    if (text.length > MAX_REASON) return setError(`The reason cannot be longer than ${MAX_REASON} characters.`);

    try {
      const r = await api.post(`/payments/${p.paymentId}/reversal`, { reason: text });
      toast.success(`Receipt ${r.receiptNo} (${formatTaka(r.amount)}) was reversed. Due is now ${formatTaka(r.due)}.`);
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
              <span className="badge badge-reversed">Reversed</span>
              <div className="muted">
                {formatDateTime(p.reversedAt)} — Reason: {p.reversalReason}
              </div>
            </>
          ) : (
            <button type="button" className="secondary" disabled={open} onClick={() => setOpen(true)}>
              <Icon name="undo" size={16} />
              Reverse
            </button>
          )}
        </td>
        <td className="action-col">
          <button
            type="button"
            className="icon-btn"
            title="Download receipt (PDF)"
            aria-label={`Download receipt ${p.receiptNo} as PDF`}
            onClick={downloadReceipt}
          >
            <Icon name="download" size={18} />
          </button>
        </td>
      </tr>
      {open && !reversed && (
        <tr className="reverse-form-row">
          <td colSpan={6}>
            <form onSubmit={confirm} noValidate className="reverse-form">
              <p className="warn">
                Reverse receipt <strong>{p.receiptNo}</strong> ({formatTaka(p.amount)})? This cannot be undone. The receipt number will not be reused, and this amount goes back into the student's due.
              </p>
              <label className="field">
                Reason for reversal (required)
                <textarea
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  rows={2}
                  maxLength={MAX_REASON}
                  placeholder="e.g. Payment was taken under the wrong student"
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
                  <Icon name="undo" size={16} />
                  {submitting ? 'Reversing…' : 'Yes, reverse'}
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
                  Cancel
                </button>
              </div>
            </form>
          </td>
        </tr>
      )}
    </>
  );
}
