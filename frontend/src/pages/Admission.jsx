import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api.js';
import { useBranch } from '../components/BranchContext.jsx';
import { useToast } from '../components/Toast.jsx';
import { formatTaka, toAsciiDigits } from '../lib/format.js';
import { allocateDiscount, discountOf, parsePercentToBp, bpToPercentText } from '../lib/money.js';
import { useSubmit } from '../lib/useSubmit.js';

// মোবাইল: ফাঁকা, '-' ও +88 বাদ দিয়ে 01XXXXXXXXX কিনা দেখি (backend-ও একই নিয়মে যাচাই করে)
function normalizeMobile(raw) {
  let s = toAsciiDigits(String(raw ?? '')).replace(/[\s-]/g, '');
  if (s.startsWith('+88')) s = s.slice(3);
  else if (s.startsWith('88') && s.length === 13) s = s.slice(2);
  return /^01[3-9]\d{8}$/.test(s) ? s : null;
}

function AccountTable({ rows, totalFee, totalDiscount, totalPayable }) {
  return (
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
        {rows.map((r) => (
          <tr key={r.courseId}>
            <td>{r.name}</td>
            <td className="num">{formatTaka(r.fee)}</td>
            <td className="num">{formatTaka(r.discount)}</td>
            <td className="num">{formatTaka(r.payable)}</td>
          </tr>
        ))}
      </tbody>
      <tfoot>
        <tr>
          <th>মোট</th>
          <th className="num">{formatTaka(totalFee)}</th>
          <th className="num">{formatTaka(totalDiscount)}</th>
          <th className="num">{formatTaka(totalPayable)}</th>
        </tr>
      </tfoot>
    </table>
  );
}

export default function Admission() {
  const { selected: branch } = useBranch();
  const toast = useToast();

  const [programs, setPrograms] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(null);

  const [name, setName] = useState('');
  const [mobile, setMobile] = useState('');
  const [programId, setProgramId] = useState('');
  const [picked, setPicked] = useState(() => new Set());
  const [discountText, setDiscountText] = useState('0');
  const [formError, setFormError] = useState(null);
  const [result, setResult] = useState(null);

  const loadPrograms = useCallback(async () => {
    setLoading(true);
    setLoadError(null);
    try {
      setPrograms(await api.get('/programs'));
    } catch (e) {
      setLoadError(e.message);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadPrograms();
  }, [loadPrograms]);

  const program = programs.find((p) => p.programId === programId) || null;
  const bp = parsePercentToBp(discountText);

  // preview: program-এ course যে ক্রমে আছে সেই ক্রমে (server-ও এই ক্রমেই ভাগ করে)
  const preview = useMemo(() => {
    if (!program) return null;
    const courses = program.courses.filter((c) => picked.has(c.courseId));
    if (courses.length === 0 || bp === null) return null;
    const fees = courses.map((c) => c.fee);
    const shares = allocateDiscount(fees, bp);
    const totalFee = fees.reduce((a, b) => a + b, 0);
    const totalDiscount = discountOf(totalFee, bp);
    return {
      rows: courses.map((c, i) => ({
        courseId: c.courseId,
        name: c.name,
        fee: c.fee,
        discount: shares[i],
        payable: c.fee - shares[i],
      })),
      totalFee,
      totalDiscount,
      totalPayable: totalFee - totalDiscount,
    };
  }, [program, picked, bp]);

  const changeProgram = (id) => {
    setProgramId(id);
    setPicked(new Set());
  };

  const toggleCourse = (courseId) =>
    setPicked((old) => {
      const next = new Set(old);
      if (next.has(courseId)) next.delete(courseId);
      else next.add(courseId);
      return next;
    });

  const [submit, submitting] = useSubmit(async (e) => {
    e.preventDefault();
    setFormError(null);

    if (!branch) return setFormError('উপরের dropdown থেকে আগে branch বাছুন।');
    const trimmed = name.trim();
    if (!trimmed) return setFormError('Student-এর নাম লিখুন।');
    const normalized = normalizeMobile(mobile);
    if (!normalized) return setFormError('মোবাইল নম্বর ঠিক নয়। ১১ digit-এর নম্বর লিখুন, যেমন 01712345678।');
    if (!program) return setFormError('Program বাছুন।');
    if (picked.size === 0) return setFormError('কমপক্ষে একটা course বাছুন।');
    if (bp === null) return setFormError('Discount ০ থেকে ১০০-এর মধ্যে হতে হবে, দশমিকের পর সর্বোচ্চ ২ ঘর (যেমন 12.5)।');

    try {
      const created = await api.post('/students', {
        name: trimmed,
        mobile: normalized,
        branchId: branch.branchId,
        programId: program.programId,
        // program-এ course যে ক্রমে আছে সেই ক্রমে পাঠাই, যাতে preview ও server-এর ভাগ এক হয়
        courseIds: program.courses.filter((c) => picked.has(c.courseId)).map((c) => c.courseId),
        discountPercent: Number(bpToPercentText(bp)),
      });
      setResult(created);
      toast.success(`${created.name}-কে ভর্তি করা হয়েছে।`);
      setName('');
      setMobile('');
      setPicked(new Set());
      setDiscountText('0');
      // fee হয়তো বদলেছে; পরের ভর্তির জন্য তালিকা নতুন করে আনি
      loadPrograms();
    } catch (err) {
      setFormError(err.message);
    }
  });

  return (
    <section>
      <h1>ভর্তি</h1>

      {!branch && (
        <div className="card">
          <p className="err">ভর্তি করতে হলে উপরের dropdown থেকে branch বাছুন। কোনো branch না থাকলে আগে Setup-এ branch তৈরি করুন।</p>
        </div>
      )}

      {result && (
        <div className="card success-card">
          <h2>ভর্তি সম্পন্ন: {result.name}</h2>
          <p className="muted">
            মোবাইল {result.mobile} · {result.programName} · {result.branchName} branch · Discount {result.discountPercent}%
          </p>
          <AccountTable
            rows={result.courses.map((c) => ({ courseId: c.courseId, name: c.courseName, fee: c.fee, discount: c.discount, payable: c.payable }))}
            totalFee={result.totalFee}
            totalDiscount={result.totalDiscount}
            totalPayable={result.totalPayable}
          />
          <p>
            <strong>মোট payable: {formatTaka(result.totalPayable)}</strong> — এখনো কোনো টাকা জমা হয়নি।
          </p>
          <div className="form-actions">
            <Link to={`/students/${result.studentId}`}>Student details দেখুন</Link>
            <button type="button" className="secondary" onClick={() => setResult(null)}>
              ঠিক আছে
            </button>
          </div>
        </div>
      )}

      <div className="card">
        {loading && programs.length === 0 && <p>Program আনা হচ্ছে…</p>}
        {loadError && (
          <p className="err">
            {loadError}{' '}
            <button type="button" className="link-btn" onClick={loadPrograms}>
              আবার চেষ্টা করুন
            </button>
          </p>
        )}
        {!loading && !loadError && programs.length === 0 && <p className="muted">কোনো program নেই। আগে Setup-এ program তৈরি করুন।</p>}

        {programs.length > 0 && (
          <form onSubmit={submit} noValidate>
            <div className="form-row">
              <label>
                Student-এর নাম
                <input value={name} onChange={(e) => setName(e.target.value)} maxLength={150} disabled={submitting} />
              </label>
              <label>
                মোবাইল
                <input
                  value={mobile}
                  onChange={(e) => setMobile(e.target.value)}
                  inputMode="tel"
                  placeholder="01712345678"
                  disabled={submitting}
                />
              </label>
              <label>
                Program
                <select value={programId} onChange={(e) => changeProgram(e.target.value)} disabled={submitting}>
                  <option value="">— বাছুন —</option>
                  {programs.map((p) => (
                    <option key={p.programId} value={p.programId}>
                      {p.name}
                    </option>
                  ))}
                </select>
              </label>
            </div>

            {program && (
              <>
                <h3>Course বাছুন (একাধিক হতে পারে)</h3>
                <div className="course-picks">
                  {program.courses.map((c) => (
                    <label key={c.courseId} className="pick">
                      <input
                        type="checkbox"
                        checked={picked.has(c.courseId)}
                        onChange={() => toggleCourse(c.courseId)}
                        disabled={submitting}
                      />
                      {c.name} — {formatTaka(c.fee)}
                    </label>
                  ))}
                </div>

                <label className="field">
                  Discount (%)
                  <input
                    value={discountText}
                    onChange={(e) => setDiscountText(e.target.value)}
                    inputMode="decimal"
                    placeholder="যেমন: 15 বা 12.5"
                    disabled={submitting}
                  />
                </label>
                {bp === null && <p className="err">Discount ০ থেকে ১০০-এর মধ্যে হতে হবে, দশমিকের পর সর্বোচ্চ ২ ঘর।</p>}

                {preview && (
                  <>
                    <h3>হিসাব (ভর্তির আগে দেখে নিন)</h3>
                    <AccountTable {...preview} />
                    <p className="muted">এটা আনুমানিক দেখানো; Save করলে server-এর হিসাব চূড়ান্ত হবে।</p>
                  </>
                )}
              </>
            )}

            <div className="form-actions">
              <button type="submit" disabled={submitting || !branch}>
                {submitting ? 'ভর্তি হচ্ছে…' : 'ভর্তি করুন'}
              </button>
            </div>
            {formError && (
              <p className="err" role="alert">
                {formError}
              </p>
            )}
          </form>
        )}
      </div>
    </section>
  );
}
