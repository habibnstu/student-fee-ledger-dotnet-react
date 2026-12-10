import { NavLink, Outlet } from 'react-router-dom';
import { useBranch } from './BranchContext.jsx';
import Icon from './Icon.jsx';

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
      <Icon name="building" size={16} />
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
        <div className="topbar-title">
          <Icon name="receipt" size={20} />
          <span>Student Fee and Due Ledger</span>
        </div>
        <nav className="nav">
          <NavLink to="/" end>
            <Icon name="home" size={16} />
            Home
          </NavLink>
          <NavLink to="/setup">
            <Icon name="settings" size={16} />
            Setup
          </NavLink>
          <NavLink to="/admission">
            <Icon name="userPlus" size={16} />
            Admission
          </NavLink>
          <NavLink to="/students">
            <Icon name="users" size={16} />
            Students
          </NavLink>
          <NavLink to="/report">
            <Icon name="banknote" size={16} />
            Collection
          </NavLink>
          <NavLink to="/dues">
            <Icon name="alert" size={16} />
            Due report
          </NavLink>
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
