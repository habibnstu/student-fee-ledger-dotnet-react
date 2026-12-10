import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api.js';
import { formatNumber, formatTaka } from '../lib/format.js';

const PAGE_SIZE = 20;

export default function StudentList() {
  const [text, setText] = useState('');
  const [query, setQuery] = useState('');
  const [page, setPage] = useState(0);
  const [reloadKey, setReloadKey] = useState(0);
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  // লেখা থামার ৩৫০ms পরে খোঁজা হয়, প্রতি অক্ষরে নয়
  useEffect(() => {
    const t = setTimeout(() => {
      setQuery(text.trim());
      setPage(0);
    }, 350);
    return () => clearTimeout(t);
  }, [text]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    const params = new URLSearchParams({ limit: String(PAGE_SIZE), offset: String(page * PAGE_SIZE) });
    if (query) params.set('q', query);

    api
      .get(`/students?${params}`, { signal: controller.signal })
      .then((res) => {
        setData(res);
        setLoading(false);
      })
      .catch((e) => {
        if (e.name === 'AbortError') return; // নতুন খোঁজা শুরু হয়েছে, এটা পুরনো
        setError(e.message);
        setLoading(false);
      });
    return () => controller.abort();
  }, [query, page, reloadKey]);

  const total = data?.total ?? 0;
  const from = total === 0 ? 0 : page * PAGE_SIZE + 1;
  const to = Math.min((page + 1) * PAGE_SIZE, total);
  const lastPage = Math.max(0, Math.ceil(total / PAGE_SIZE) - 1);

  return (
    <section>
      <h1>Student তালিকা</h1>

      <div className="card">
        <label className="field">
          নাম বা মোবাইল দিয়ে খুঁজুন
          <input
            type="search"
            value={text}
            onChange={(e) => setText(e.target.value)}
            placeholder="যেমন: রহিম বা 01712"
            maxLength={100}
          />
        </label>

        {error && (
          <p className="err" role="alert">
            {error}{' '}
            <button type="button" className="link-btn" onClick={() => setReloadKey((k) => k + 1)}>
              আবার চেষ্টা করুন
            </button>
          </p>
        )}

        {loading && !data && !error && <p>আনা হচ্ছে…</p>}

        {/* error-এর সময় পুরনো খোঁজার তালিকা দেখালে মনে হবে ওটাই নতুন খোঁজার ফল, তাই লুকাই */}
        {data && !error && (
          <>
            {data.items.length === 0 ? (
              <p className="muted">{query ? `"${query}" নামে বা মোবাইলে কোনো student পাওয়া যায়নি।` : 'এখনো কোনো student ভর্তি হয়নি।'}</p>
            ) : (
              <div className={loading ? 'table-wrap loading' : 'table-wrap'}>
                <table className="table">
                  <thead>
                    <tr>
                      <th>নাম</th>
                      <th>মোবাইল</th>
                      <th>Program</th>
                      <th>Branch</th>
                      <th className="num">মোট payable</th>
                      <th className="num">মোট জমা</th>
                      <th className="num">Due</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.items.map((s) => (
                      <tr key={s.studentId}>
                        <td>
                          <Link to={`/students/${s.studentId}`}>{s.name}</Link>
                        </td>
                        <td>{s.mobile}</td>
                        <td>{s.programName}</td>
                        <td>{s.branchName}</td>
                        <td className="num">{formatTaka(s.totalPayable)}</td>
                        <td className="num">{formatTaka(s.totalPaid)}</td>
                        <td className={s.due > 0 ? 'num due' : 'num paid'}>{formatTaka(s.due)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {total > 0 && (
              <div className="pager">
                <button type="button" className="secondary" disabled={page === 0 || loading} onClick={() => setPage((p) => p - 1)}>
                  ← আগের
                </button>
                <span>
                  {formatNumber(from)}–{formatNumber(to)} / মোট {formatNumber(total)} জন
                </span>
                <button type="button" className="secondary" disabled={page >= lastPage || loading} onClick={() => setPage((p) => p + 1)}>
                  পরের →
                </button>
              </div>
            )}
          </>
        )}
      </div>
    </section>
  );
}
