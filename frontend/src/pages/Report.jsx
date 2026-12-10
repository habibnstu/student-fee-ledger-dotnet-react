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
      setError('তারিখ বেছে নিন।');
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
      <h1>দৈনিক collection</h1>
      <p className="muted">
        দিন মানে বাংলাদেশের দিন (রাত ১২টা থেকে পরের রাত ১২টা)। Payment গোনা হয় টাকা নেওয়ার দিনে, reverse গোনা হয় reverse করার দিনে। পরে reverse হলেও আগের দিনের হিসাব বদলায় না।
      </p>

      <div className="card">
        <div className="form-row">
          <label>
            তারিখ
            <input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
          </label>
          <button type="button" className="secondary" onClick={() => setDate(dhakaToday())}>
            আজ
          </button>
          <button type="button" className="secondary" onClick={retry} disabled={loading || !branch}>
            আবার আনুন
          </button>
        </div>
        <p className="muted">
          {branch ? `${String(branch.branchNo).padStart(3, '0')} — ${branch.name} branch-এর হিসাব` : 'উপরের dropdown থেকে branch বাছুন।'}
        </p>
      </div>

      {error && (
        <div className="card" role="alert">
          <p className="err">{error}</p>
          <button type="button" onClick={retry}>
            আবার চেষ্টা করুন
          </button>
        </div>
      )}

      {/* branch তালিকাই না এলে (server বন্ধ) আসল সমস্যা বলি; "branch বাছুন" বললে বিভ্রান্তি হয় */}
      {!branch && branchError && (
        <div className="card" role="alert">
          <p className="err">{branchError}</p>
          <button type="button" onClick={reloadBranches}>
            আবার চেষ্টা করুন
          </button>
        </div>
      )}

      {!branch && !branchError && !branchLoading && !error && (
        <div className="card">
          <p>
            কোনো branch বাছা হয়নি। <Link to="/setup">Setup</Link>-এ branch তৈরি করে উপরের dropdown থেকে বাছুন।
          </p>
        </div>
      )}

      {report && (
        <div className={loading ? 'table-wrap loading' : undefined}>
          <div className="summary">
            <div className="stat stat-paid">
              <span>Payment ({formatNumber(report.paymentCount)}টি)</span>
              <strong>{formatTaka(report.paymentTotal)}</strong>
            </div>
            <div className="stat stat-due">
              <span>Reverse ({formatNumber(report.reversalCount)}টি)</span>
              <strong>{formatTaka(report.reversalTotal)}</strong>
            </div>
            <div className="stat">
              <span>নিট collection</span>
              <strong>{formatTaka(report.netTotal)}</strong>
            </div>
          </div>

          {report.listsTruncated && (
            <p className="warn">এই দিনে অনেক লেনদেন, তালিকায় প্রথম ১০০০টি দেখানো হচ্ছে। উপরের যোগফল সবগুলোর।</p>
          )}

          <div className="card">
            <h2>{formatDate(report.periodStart)}-এর Payment</h2>
            {report.payments.length === 0 ? (
              <p className="muted">এই দিনে কোনো payment নেই।</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>রসিদ নম্বর</th>
                      <th>Student</th>
                      <th className="num">টাকা</th>
                      <th>সময়</th>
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
            <h2>এই দিনে করা Reverse</h2>
            {report.reversals.length === 0 ? (
              <p className="muted">এই দিনে কোনো reverse হয়নি।</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>রসিদ নম্বর</th>
                      <th>Student</th>
                      <th className="num">টাকা</th>
                      <th>Reverse-এর সময়</th>
                      <th>কারণ</th>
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
