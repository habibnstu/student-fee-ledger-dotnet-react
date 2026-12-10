import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api, ApiError } from '../api.js';
import PaymentSection from '../components/PaymentSection.jsx';
import { formatDateTime, formatNumber, formatTaka } from '../lib/format.js';

export default function StudentDetails() {
  const { studentId } = useParams();
  const [student, setStudent] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [notFound, setNotFound] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    setNotFound(false);
    api
      .get(`/students/${studentId}`, { signal: controller.signal })
      .then((s) => {
        setStudent(s);
        setLoading(false);
      })
      .catch((e) => {
        if (e.name === 'AbortError') return;
        if (e instanceof ApiError && e.status === 404) setNotFound(true);
        else setError(e.message);
        setLoading(false);
      });
    return () => controller.abort();
  }, [studentId, reloadKey]);

  // payment-এর পর পুনরায় আনা: ঘুরন্ত ছাড়াই, আর ব্যর্থ হলে পুরনো অঙ্কের উপর লাল বার্তা
  const refresh = () => setReloadKey((k) => k + 1);

  if (loading && !student) return <p>Loading…</p>;

  if (notFound) {
    return (
      <section>
        <h1>Student not found</h1>
        <p>There is no student at this address.</p>
        <Link to="/students">Back to students</Link>
      </section>
    );
  }

  if (error && !student) {
    return (
      <section>
        <p className="err" role="alert">
          {error}
        </p>
        <button type="button" onClick={() => setReloadKey((k) => k + 1)}>
          Try again
        </button>{' '}
        <Link to="/students">Back to students</Link>
      </section>
    );
  }

  const s = student;
  return (
    <section>
      <p>
        <Link to="/students">← Students</Link>
      </p>
      {error && (
        <p className="err" role="alert">
          Could not load the latest state: {error} The figures below may be out of date.{' '}
          <button type="button" className="link-btn" onClick={refresh}>
            Try again
          </button>
        </p>
      )}
      <h1>{s.name}</h1>
      <p className="muted">
        Mobile {s.mobile} · {s.programName} · admitted at {s.branchName} branch on {formatDateTime(s.createdAt)}
      </p>

      <div className="summary">
        <div className="stat">
          <span>Total payable</span>
          <strong>{formatTaka(s.totalPayable)}</strong>
        </div>
        <div className="stat">
          <span>Total paid</span>
          <strong>{formatTaka(s.totalPaid)}</strong>
        </div>
        <div className={s.due > 0 ? 'stat stat-due' : 'stat stat-paid'}>
          <span>Due</span>
          <strong>{formatTaka(s.due)}</strong>
        </div>
      </div>

      <div className="card">
        <h2>Course-wise breakdown</h2>
        <p className="muted">Fee and discount at the time of admission; they do not change if the course fee changes later. Discount {formatNumber(s.discountPercent)}%.</p>
        <table className="table">
          <thead>
            <tr>
              <th>Course</th>
              <th className="num">Fee</th>
              <th className="num">Discount</th>
              <th className="num">Payable</th>
            </tr>
          </thead>
          <tbody>
            {s.courses.map((c) => (
              <tr key={c.courseId}>
                <td>{c.courseName}</td>
                <td className="num">{formatTaka(c.fee)}</td>
                <td className="num">{formatTaka(c.discount)}</td>
                <td className="num">{formatTaka(c.payable)}</td>
              </tr>
            ))}
          </tbody>
          <tfoot>
            <tr>
              <th>Total</th>
              <th className="num">{formatTaka(s.totalFee)}</th>
              <th className="num">{formatTaka(s.totalDiscount)}</th>
              <th className="num">{formatTaka(s.totalPayable)}</th>
            </tr>
          </tfoot>
        </table>
      </div>

      <PaymentSection student={s} onChanged={refresh} />
    </section>
  );
}
