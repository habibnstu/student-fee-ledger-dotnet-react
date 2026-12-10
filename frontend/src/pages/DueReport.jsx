import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api.js';
import { useBranch } from '../components/BranchContext.jsx';
import { formatNumber, formatTaka } from '../lib/format.js';

export default function DueReport() {
  const { selected: branch, error: branchError, loading: branchLoading, reload: reloadBranches } = useBranch();
  const [report, setReport] = useState(null);
  const [error, setError] = useState(null);
  const [loading, setLoading] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);
  const retry = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    if (!branch) return undefined;
    const ctrl = new AbortController();
    setLoading(true);
    setError(null);
    api
      .get(`/branches/${branch.branchId}/dues`, { signal: ctrl.signal })
      .then((r) => {
        setReport(r);
        setLoading(false);
      })
      .catch((err) => {
        if (err.name === 'AbortError') return;
        setReport(null);
        setError(err.message);
        setLoading(false);
      });
    return () => ctrl.abort();
  }, [branch, reloadKey]);

  return (
    <div>
      <h1>Due report</h1>
      <p className="muted">
        এই branch-এ ভর্তি হওয়া যাদের এখনো টাকা বাকি, program অনুযায়ী ভাগ করে। Reverse হওয়া payment জমার হিসাবে ধরা হয় না, তাই reverse করলে due ফিরে আসে।
      </p>

      <div className="card">
        <div className="form-row">
          <button type="button" className="secondary" onClick={retry} disabled={loading || !branch}>
            আবার আনুন
          </button>
        </div>
        <p className="muted">
          {branch ? `${String(branch.branchNo).padStart(3, '0')} — ${branch.name} branch` : 'উপরের dropdown থেকে branch বাছুন।'}
        </p>
      </div>

      {!branch && branchError && (
        <div className="card" role="alert">
          <p className="err">{branchError}</p>
          <button type="button" onClick={reloadBranches}>
            আবার চেষ্টা করুন
          </button>
        </div>
      )}
      {!branch && !branchError && !branchLoading && (
        <div className="card">
          <p>
            কোনো branch বাছা হয়নি। <Link to="/setup">Setup</Link>-এ branch তৈরি করে উপরের dropdown থেকে বাছুন।
          </p>
        </div>
      )}

      {error && (
        <div className="card" role="alert">
          <p className="err">{error}</p>
          <button type="button" onClick={retry}>
            আবার চেষ্টা করুন
          </button>
        </div>
      )}

      {report && (
        <div className={loading ? 'table-wrap loading' : undefined}>
          <div className="summary">
            <div className="stat stat-due">
              <span>মোট due ({formatNumber(report.studentCount)} জন)</span>
              <strong>{formatTaka(report.totalDue)}</strong>
            </div>
            <div className="stat">
              <span>তাদের মোট payable</span>
              <strong>{formatTaka(report.totalPayable)}</strong>
            </div>
            <div className="stat stat-paid">
              <span>তাদের জমা</span>
              <strong>{formatTaka(report.totalPaid)}</strong>
            </div>
          </div>

          {report.programs.length === 0 && (
            <div className="card">
              <p className="ok">এই branch-এ কারো কোনো due নেই।</p>
            </div>
          )}

          {report.programs.map((g) => (
            <div className="card" key={g.programId}>
              <h2>{g.programName}</h2>
              <p className="muted">
                {formatNumber(g.studentCount)} জনের due — মোট {formatTaka(g.totalDue)} (payable {formatTaka(g.totalPayable)}, জমা {formatTaka(g.totalPaid)})
              </p>
              {g.truncated && (
                <p className="warn">
                  সবচেয়ে বেশি due-র {formatNumber(g.students.length)} জন দেখানো হচ্ছে। উপরের সংখ্যা সবার।
                </p>
              )}
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Student</th>
                      <th>মোবাইল</th>
                      <th className="num">Payable</th>
                      <th className="num">জমা</th>
                      <th className="num">Due</th>
                    </tr>
                  </thead>
                  <tbody>
                    {g.students.map((s) => (
                      <tr key={s.studentId}>
                        <td>
                          <Link to={`/students/${s.studentId}`}>{s.name}</Link>
                        </td>
                        <td>{s.mobile}</td>
                        <td className="num">{formatTaka(s.totalPayable)}</td>
                        <td className="paid">{formatTaka(s.totalPaid)}</td>
                        <td className="due">{formatTaka(s.due)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
