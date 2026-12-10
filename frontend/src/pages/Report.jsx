import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api.js';
import { useBranch } from '../components/BranchContext.jsx';
import { formatDate, formatDateTime, formatNumber, formatTaka } from '../lib/format.js';

// আজকের তারিখ বাংলাদেশের হিসাবে (YYYY-MM-DD), browser-এর timezone যা-ই হোক
function dhakaToday() {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Dhaka' }).format(new Date());
}

export default function Report() {
  const { selected: branch, error: branchError, loading: branchLoading, reload: reloadBranches } = useBranch();
  const [date, setDate] = useState(dhakaToday);
  const [report, setReport] = useState(null);
  const [error, setError] = useState(null);
  const [loading, setLoading] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);
  const retry = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    if (!branch) return undefined;
    if (!/^\d{4}-\d{2}-\d{2}$/.test(date)) {
      setReport(null);
      setError('Select a date.');
      return undefined;
    }
    const ctrl = new AbortController();
    setLoading(true);
    setError(null);
    api
      .get(`/branches/${branch.branchId}/collections?date=${date}`, { signal: ctrl.signal })
      .then((r) => {
        setReport(r);
        setLoading(false);
      })
      .catch((err) => {
        if (err.name === 'AbortError') return;
        setReport(null); // error-এর নিচে পুরনো সংখ্যা থাকলে বিভ্রান্তি হয়
        setError(err.message);
        setLoading(false);
      });
    return () => ctrl.abort();
  }, [branch, date, reloadKey]);

  return (
    <div>
      <h1>Daily collection</h1>
      <p className="muted">
        A day means a Bangladesh day (12:00 AM to the next 12:00 AM). A payment is counted on the day it was received and a reversal on the day it was made. Reversing a payment later does not change earlier figures.
      </p>

      <div className="card">
        <div className="form-row">
          <label>
            Date
            <input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
          </label>
          <button type="button" className="secondary" onClick={() => setDate(dhakaToday())}>
            Today
          </button>
          <button type="button" className="secondary" onClick={retry} disabled={loading || !branch}>
            Reload
          </button>
        </div>
        <p className="muted">
          {branch ? `${String(branch.branchNo).padStart(3, '0')} — ${branch.name} branch report` : 'Select a branch from the dropdown at the top.'}
        </p>
      </div>

      {error && (
        <div className="card" role="alert">
          <p className="err">{error}</p>
          <button type="button" onClick={retry}>
            Try again
          </button>
        </div>
      )}

      {/* branch তালিকাই না এলে (server বন্ধ) আসল সমস্যা বলি; "branch বাছুন" বললে বিভ্রান্তি হয় */}
      {!branch && branchError && (
        <div className="card" role="alert">
          <p className="err">{branchError}</p>
          <button type="button" onClick={reloadBranches}>
            Try again
          </button>
        </div>
      )}

      {!branch && !branchError && !branchLoading && !error && (
        <div className="card">
          <p>
            No branch is selected. Create a branch in <Link to="/setup">Setup</Link> and select it from the dropdown at the top.
          </p>
        </div>
      )}

      {report && (
        <div className={loading ? 'table-wrap loading' : undefined}>
          <div className="summary">
            <div className="stat stat-paid">
              <span>Payments ({formatNumber(report.paymentCount)})</span>
              <strong>{formatTaka(report.paymentTotal)}</strong>
            </div>
            <div className="stat stat-due">
              <span>Reversals ({formatNumber(report.reversalCount)})</span>
              <strong>{formatTaka(report.reversalTotal)}</strong>
            </div>
            <div className="stat">
              <span>Net collection</span>
              <strong>{formatTaka(report.netTotal)}</strong>
            </div>
          </div>

          {report.listsTruncated && (
            <p className="warn">Many transactions on this day; the list shows the first 1000. The totals above include all of them.</p>
          )}

          <div className="card">
            <h2>Payments on {formatDate(report.periodStart)}</h2>
            {report.payments.length === 0 ? (
              <p className="muted">No payments on this day.</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Receipt no.</th>
                      <th>Student</th>
                      <th className="num">Amount</th>
                      <th>Time</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.payments.map((p) => (
                      <tr key={p.paymentId}>
                        <td>{p.receiptNo}</td>
                        <td>
                          <Link to={`/students/${p.studentId}`}>{p.studentName}</Link>
                        </td>
                        <td className="num">{formatTaka(p.amount)}</td>
                        <td>{formatDateTime(p.receivedAt)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card">
            <h2>Reversals made on this day</h2>
            {report.reversals.length === 0 ? (
              <p className="muted">No reversals on this day.</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Receipt no.</th>
                      <th>Student</th>
                      <th className="num">Amount</th>
                      <th>Reversed at</th>
                      <th>Reason</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.reversals.map((r) => (
                      <tr key={r.paymentId}>
                        <td>{r.receiptNo}</td>
                        <td>
                          <Link to={`/students/${r.studentId}`}>{r.studentName}</Link>
                        </td>
                        <td className="num">{formatTaka(r.amount)}</td>
                        <td>{formatDateTime(r.reversedAt)}</td>
                        <td>{r.reason}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
