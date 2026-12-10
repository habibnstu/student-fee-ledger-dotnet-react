import { NavLink, Outlet } from 'react-router-dom';
import { useBranch } from './BranchContext.jsx';

function BranchPicker() {
  const { branches, loading, error, reload, selectedId, select } = useBranch();

  if (loading && branches.length === 0) return <span className="topbar-note">Loading branches…</span>;

  if (error) {
    return (
      <span className="topbar-note topbar-error">
        Could not load branches
        <button type="button" className="link-btn" onClick={reload}>
          Try again
        </button>
      </span>
    );
  }

  if (branches.length === 0) {
    return (
      <span className="topbar-note">
        No branch yet —{' '}
        <NavLink to="/setup" className="topbar-link">
          create one in Setup
        </NavLink>
      </span>
    );
  }

  return (
    <label className="branch-picker">
      Your branch:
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
        <div className="topbar-title">Student Fee and Due Ledger</div>
        <nav className="nav">
          <NavLink to="/" end>
            Home
          </NavLink>
          <NavLink to="/setup">Setup</NavLink>
          <NavLink to="/admission">Admission</NavLink>
          <NavLink to="/students">Students</NavLink>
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
