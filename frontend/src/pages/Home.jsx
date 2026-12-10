import { useCallback, useEffect, useState } from 'react';
import { api } from '../api.js';
import Icon, { PageTitle } from '../components/Icon.jsx';
import { formatDate, formatNumber, formatTaka } from '../lib/format.js';

function Stat({ label, value, icon, tone = '' }) {
  return (
    <div className={`kpi ${tone}`}>
      <div className="kpi-text">
        <span>{label}</span>
        <strong>{value}</strong>
      </div>
      <div className="kpi-icon">
        <Icon name={icon} size={20} />
      </div>
    </div>
  );
}

// Branch অনেক হলেও পাতা ছোট থাকে: সবচেয়ে বেশি due-র এতগুলো দেখাই; ওপরের যোগফল সবসময় সব branch-এর
const BRANCH_ROWS = 10;

function Dashboard() {
  const [data, setData] = useState(null);
  const [error, setError] = useState(null);
  const [loading, setLoading] = useState(true);
  const [reloadKey, setReloadKey] = useState(0);
  const retry = useCallback(() => setReloadKey((k) => k + 1), []);

  useEffect(() => {
    const ctrl = new AbortController();
    setLoading(true);
    setError(null);
    api
      .get('/dashboard', { signal: ctrl.signal })
      .then((d) => {
        setData(d);
        setLoading(false);
      })
      .catch((e) => {
        if (e.name === 'AbortError') return;
        setData(null); // error-এর নিচে পুরনো সংখ্যা থাকলে বিভ্রান্তি হয়
        setError(e.message);
        setLoading(false);
      });
    return () => ctrl.abort();
  }, [reloadKey]);

  if (loading && !data) return <p>Loading dashboard…</p>;

  if (error) {
    return (
      <div>
        <p className="err">{error}</p>
        <button type="button" onClick={retry}>
          Try again
        </button>
      </div>
    );
  }

  if (!data) return null;

  const topBranches = [...data.branches].sort((a, b) => b.totalDue - a.totalDue || a.branchNo - b.branchNo).slice(0, BRANCH_ROWS);

  return (
    <>
      <div className="summary">
        <Stat label="Branches" value={formatNumber(data.branchCount)} icon="building" />
        <Stat label="Programs" value={formatNumber(data.programCount)} icon="book" />
        <Stat label="Courses" value={formatNumber(data.courseCount)} icon="layers" />
        <Stat label="Students" value={formatNumber(data.studentCount)} icon="users" />
      </div>

      <h3>Fees</h3>
      <div className="summary">
        <Stat label="Total payable" value={formatTaka(data.totalPayable)} icon="receipt" />
        <Stat label="Collected" value={formatTaka(data.totalPaid)} icon="trendUp" tone="stat-paid" />
        <Stat label="Total due" value={formatTaka(data.totalDue)} icon="alert" tone="stat-due" />
        <Stat label="Students with due" value={formatNumber(data.studentsWithDue)} icon="users" tone="stat-due" />
      </div>

      <h3>Today ({formatDate(data.today)}, Bangladesh time)</h3>
      <div className="summary">
        <Stat label={`Payments (${formatNumber(data.todayPaymentCount)})`} value={formatTaka(data.todayPaymentTotal)} icon="wallet" />
        <Stat label="Reversals" value={formatTaka(data.todayReversalTotal)} icon="undo" />
        <Stat label="Net collection" value={formatTaka(data.todayNet)} icon="trendUp" tone="stat-paid" />
      </div>

      <h3>Branches</h3>
      {data.branches.length === 0 ? (
        <p className="muted">No branches yet. Create one in Setup.</p>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Branch</th>
                <th className="num">Students</th>
                <th className="num">With due</th>
                <th className="num">Total payable</th>
                <th className="num">Collected</th>
                <th className="num">Due</th>
              </tr>
            </thead>
            <tbody>
              {topBranches.map((b) => (
                <tr key={b.branchId}>
                  <td>
                    {String(b.branchNo).padStart(3, '0')} — {b.name}
                  </td>
                  <td className="num">{formatNumber(b.studentCount)}</td>
                  <td className="num">{formatNumber(b.studentsWithDue)}</td>
                  <td className="num">{formatTaka(b.totalPayable)}</td>
                  <td className="num">{formatTaka(b.totalPaid)}</td>
                  <td className="num due">{formatTaka(b.totalDue)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="muted">
        {data.branches.length > BRANCH_ROWS ? `Showing the ${BRANCH_ROWS} branches with the highest due (of ${formatNumber(data.branches.length)}). The totals above include all branches. ` : ''}
        Students are counted under the branch they were admitted at. Reversed payments are not counted as collected.
      </p>
    </>
  );
}

export default function Home() {
  const [state, setState] = useState({ loading: true, error: null });

  const check = useCallback(async () => {
    setState({ loading: true, error: null });
    try {
      await api.get('/health');
      setState({ loading: false, error: null });
    } catch (e) {
      setState({ loading: false, error: e.message });
    }
  }, []);

  useEffect(() => {
    check();
  }, [check]);

  return (
    <section>
      <PageTitle icon="dashboard">Dashboard</PageTitle>
      <p className="muted">A system to manage student fees, payments and dues.</p>

      <Dashboard />

      <div className="status-line">
        {state.loading && <span>Checking server…</span>}
        {!state.loading && !state.error && (
          <>
            <span className="dot" />
            <span>The server and database are running normally.</span>
          </>
        )}
        {state.error && (
          <>
            <span className="dot dot-err" />
            <span className="err-text">{state.error}</span>
            <button type="button" className="secondary" onClick={check}>
              Try again
            </button>
          </>
        )}
      </div>
    </section>
  );
}
