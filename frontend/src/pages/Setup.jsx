import { useState } from 'react';
import { api } from '../api.js';
import { useBranch } from '../components/BranchContext.jsx';
import ProgramSection from '../components/ProgramSection.jsx';
import { useToast } from '../components/Toast.jsx';
import { formatDateTime } from '../lib/format.js';
import { useSubmit } from '../lib/useSubmit.js';

function BranchSection() {
  const { branches, loading, error, reload } = useBranch();
  const toast = useToast();
  const [name, setName] = useState('');
  const [branchNo, setBranchNo] = useState('');
  const [formError, setFormError] = useState(null);

  const [submit, submitting] = useSubmit(async (e) => {
    e.preventDefault();
    setFormError(null);

    const trimmed = name.trim();
    if (!trimmed) return setFormError('Branch-এর নাম লিখুন।');
    if (trimmed.length > 100) return setFormError('Branch-এর নাম ১০০ অক্ষরের বেশি হতে পারবে না।');

    const body = { name: trimmed };
    if (branchNo.trim() !== '') {
      const no = Number(branchNo);
      if (!Number.isInteger(no) || no < 1 || no > 999) {
        return setFormError('Branch নম্বর ১ থেকে ৯৯৯-এর মধ্যে একটা পূর্ণ সংখ্যা হতে হবে। অটো নম্বর চাইলে ঘরটা খালি রাখুন।');
      }
      body.branchNo = no;
    }

    try {
      const created = await api.post('/branches', body);
      toast.success(`"${created.name}" branch তৈরি হয়েছে।`);
      setName('');
      setBranchNo('');
      await reload();
    } catch (err) {
      setFormError(err.message);
    }
  });

  return (
    <div className="card">
      <h2>Branch</h2>

      <form onSubmit={submit} className="form-row" noValidate>
        <label>
          নাম
          <input
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={100}
            placeholder="যেমন: ঢাকা - মিরপুর"
            disabled={submitting}
          />
        </label>
        <label>
          Branch নম্বর (ঐচ্ছিক)
          <input
            value={branchNo}
            onChange={(e) => setBranchNo(e.target.value)}
            inputMode="numeric"
            placeholder="অটো"
            disabled={submitting}
          />
        </label>
        <button type="submit" disabled={submitting}>
          {submitting ? 'তৈরি হচ্ছে…' : 'Branch তৈরি করুন'}
        </button>
      </form>
      {formError && (
        <p className="err" role="alert">
          {formError}
        </p>
      )}
      <p className="muted">Branch নম্বর receipt নম্বরের প্রথম ৩ digit হবে (যেমন ০০১ → ০০১০০০০০০১)।</p>

      <h3>সব branch</h3>
      {loading && branches.length === 0 && <p>আনা হচ্ছে…</p>}
      {error && (
        <p className="err">
          {error}{' '}
          <button type="button" className="link-btn" onClick={reload}>
            আবার চেষ্টা করুন
          </button>
        </p>
      )}
      {!loading && !error && branches.length === 0 && <p className="muted">এখনো কোনো branch নেই। উপরের form থেকে তৈরি করুন।</p>}
      {branches.length > 0 && (
        <table className="table">
          <thead>
            <tr>
              <th>নম্বর</th>
              <th>নাম</th>
              <th>তৈরি হয়েছে</th>
            </tr>
          </thead>
          <tbody>
            {branches.map((b) => (
              <tr key={b.branchId}>
                <td>{String(b.branchNo).padStart(3, '0')}</td>
                <td>{b.name}</td>
                <td>{formatDateTime(b.createdAt)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}

export default function Setup() {
  return (
    <section>
      <h1>Setup (admin)</h1>
      <BranchSection />
      <ProgramSection />
    </section>
  );
}
