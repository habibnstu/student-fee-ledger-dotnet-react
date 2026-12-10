import { useState } from 'react';
import { api } from '../api.js';
import Icon, { PageTitle } from '../components/Icon.jsx';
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
    if (!trimmed) return setFormError('Enter the branch name.');
    if (trimmed.length > 100) return setFormError('The branch name cannot be longer than 100 characters.');

    const body = { name: trimmed };
    if (branchNo.trim() !== '') {
      const no = Number(branchNo);
      if (!Number.isInteger(no) || no < 1 || no > 999) {
        return setFormError('The branch number must be a whole number between 1 and 999. Leave it empty for an automatic number.');
      }
      body.branchNo = no;
    }

    try {
      const created = await api.post('/branches', body);
      toast.success(`Branch "${created.name}" was created.`);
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

      <form onSubmit={submit} className="form-row inline-actions" noValidate>
        <label>
          Name
          <input
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={100}
            placeholder="e.g. Dhaka - Mirpur"
            disabled={submitting}
          />
        </label>
        <label>
          Branch number (optional)
          <input
            value={branchNo}
            onChange={(e) => setBranchNo(e.target.value)}
            inputMode="numeric"
            placeholder="Auto"
            disabled={submitting}
          />
        </label>
        <button type="submit" disabled={submitting}>
          <Icon name="plus" size={16} />
          {submitting ? 'Creating…' : 'Create branch'}
        </button>
      </form>
      {formError && (
        <p className="err" role="alert">
          {formError}
        </p>
      )}

      <h3>All branches</h3>
      {loading && branches.length === 0 && <p>Loading…</p>}
      {error && (
        <p className="err">
          {error}{' '}
          <button type="button" className="link-btn" onClick={reload}>
            Try again
          </button>
        </p>
      )}
      {!loading && !error && branches.length === 0 && <p className="muted">No branches yet. Create one using the form above.</p>}
      {branches.length > 0 && (
        <table className="table">
          <thead>
            <tr>
              <th>No.</th>
              <th>Name</th>
              <th>Created</th>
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
      <PageTitle icon="settings">Setup (admin)</PageTitle>
      <div className="two-col">
        <BranchSection />
        <ProgramSection />
      </div>
    </section>
  );
}
