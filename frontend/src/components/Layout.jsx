import { NavLink, Outlet } from 'react-router-dom';

export default function Layout() {
  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-title">Student Fee ও Due Ledger</div>
        <nav className="nav">
          <NavLink to="/" end>
            হোম
          </NavLink>
        </nav>
      </header>
      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}
