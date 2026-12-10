import { NavLink, Outlet } from 'react-router-dom';
import { useBranch } from './BranchContext.jsx';

function BranchPicker() {
  const { branches, loading, error, reload, selectedId, select } = useBranch();

  if (loading && branches.length === 0) return <span className="topbar-note">Branch আনা হচ্ছে…</span>;

  if (error) {
    return (
      <span className="topbar-note topbar-error">
        Branch তালিকা আনা যায়নি
        <button type="button" className="link-btn" onClick={reload}>
          আবার চেষ্টা করুন
        </button>
      </span>
    );
  }

  if (branches.length === 0) {
    return (
      <span className="topbar-note">
        কোনো branch নেই —{' '}
        <NavLink to="/setup" className="topbar-link">
          Setup-এ গিয়ে তৈরি করুন
        </NavLink>
      </span>
    );
  }

  return (
    <label className="branch-picker">
      আপনার branch:
      <select value={selectedId} onChange={(e) => select(e.target.value)}>
        {branches.map((b) => (
          <option key={b.branchId} value={b.branchId}>
            {String(b.branchNo).padStart(3, '0')} — {b.name}
          </option>
        ))}
      </select>
    </label>
  );
}

export default function Layout() {
  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-title">Student Fee ও Due Ledger</div>
        <nav className="nav">
          <NavLink to="/" end>
            হোম
          </NavLink>
          <NavLink to="/setup">Setup</NavLink>
          <NavLink to="/admission">ভর্তি</NavLink>
          <NavLink to="/students">Student তালিকা</NavLink>
          <NavLink to="/report">Collection</NavLink>
          <NavLink to="/dues">Due report</NavLink>
        </nav>
        <div className="topbar-spacer" />
        <BranchPicker />
      </header>
      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}
